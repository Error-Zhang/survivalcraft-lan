using System.Globalization;
using System.Xml.Linq;

namespace Game;

internal sealed class WorldLocalPlayerSnapshots {
    readonly XElement m_players;
    readonly XElement m_offlinePlayerEntities;
    readonly XElement[] m_entities;
    readonly Dictionary<int, XElement[]> m_parentLinks;
    readonly HashSet<int> m_playerIndices;
    readonly int m_maxEntityId;

    WorldLocalPlayerSnapshots(XElement players, XElement offlinePlayerEntities, XElement[] entities, Dictionary<int, XElement[]> parentLinks,
        HashSet<int> playerIndices, int maxEntityId) {
        m_players = players;
        m_offlinePlayerEntities = offlinePlayerEntities;
        m_entities = entities;
        m_parentLinks = parentLinks;
        m_playerIndices = playerIndices;
        m_maxEntityId = maxEntityId;
    }

    internal bool ReservesPlayerIndex(int index) => m_playerIndices.Contains(index);

    internal bool ActivatePlayer(int index) => m_playerIndices.Remove(index);

    internal void DeactivatePlayer(int index) => m_playerIndices.Add(index);

    internal static WorldLocalPlayerSnapshots Detach(XElement project) {
        XElement playersSubsystem = FindValues(project.Element("Subsystems"), "Players");
        XElement players = FindValues(playersSubsystem, "Players");
        XElement offlinePlayerEntities = FindValues(playersSubsystem, "OfflinePlayerEntities");
        XElement entityList = project.Element("Entities");
        XElement[] playerEntities = entityList?.Elements("Entity").Where(entity => FindValues(entity, "Player") != null).ToArray() ?? [];
        if (players?.HasElements != true && offlinePlayerEntities?.HasElements != true && playerEntities.Length == 0) {
            return null;
        }

        HashSet<int> entityIds = [];
        HashSet<int> playerIndices = [];
        if (players != null) {
            foreach (XElement player in players.Elements("Values")) {
                AddPlayerIndex(playerIndices, player);
            }
        }
        if (offlinePlayerEntities != null) {
            foreach (XElement entity in offlinePlayerEntities.Elements("Values")) {
                if (int.TryParse((string)entity.Attribute("Name"), NumberStyles.None, CultureInfo.InvariantCulture, out int index)) {
                    playerIndices.Add(index);
                }
            }
        }

        foreach (XElement entity in playerEntities) {
            int? id = (int?)entity.Attribute("Id");
            if (id is not > 0 || !entityIds.Add(id.Value)) {
                throw new InvalidDataException("本地玩家实体缺少有效且唯一的 ID。");
            }
            AddPlayerIndex(playerIndices, FindValues(entity, "Player"));
        }

        Dictionary<int, XElement[]> parentLinks = [];
        if (entityIds.Count > 0) {
            foreach (XElement entity in entityList.Elements("Entity")) {
                int? id = (int?)entity.Attribute("Id");
                if (!id.HasValue || entityIds.Contains(id.Value)) {
                    continue;
                }
                // 父体休眠期间保留仍在世界中的子体对它的磁盘引用。
                XElement body = FindValues(entity, "Body");
                string parent = (string)FindValue(body, "ParentBody")?.Attribute("Value");
                if (TryGetTargetId(parent, out int target) && entityIds.Contains(target)) {
                    parentLinks.Add(id.Value, body.Elements("Value").Where(element => (string)element.Attribute("Name")
                        is "ParentBody" or "ParentBodyPositionOffset" or "ParentBodyRotationOffset").ToArray());
                }
            }
        }

        players?.Remove();
        offlinePlayerEntities?.Remove();
        foreach (XElement entity in playerEntities) {
            entity.Remove();
        }
        return new WorldLocalPlayerSnapshots(players, offlinePlayerEntities, playerEntities, parentLinks, playerIndices, entityIds.DefaultIfEmpty().Max());
    }

    internal int GetNextEntityId(int nextId) => m_maxEntityId < int.MaxValue ? Math.Max(nextId, m_maxEntityId + 1) : nextId;

    internal void Restore(XElement project) {
        XElement playersSubsystem = FindValues(project.Element("Subsystems"), "Players")
            ?? throw new InvalidDataException("存档缺少玩家子系统。");
        RestoreValues(playersSubsystem, m_players);
        RestoreValues(playersSubsystem, m_offlinePlayerEntities);

        if (m_entities.Length == 0) {
            return;
        }
        XElement entityList = project.Element("Entities") ?? throw new InvalidDataException("存档缺少实体列表。");
        HashSet<int> ids = [];
        foreach (XElement entity in entityList.Elements("Entity")) {
            int id = (int)entity.Attribute("Id");
            ids.Add(id);
            if (m_parentLinks.TryGetValue(id, out XElement[] parentLink) && FindValues(entity, "Body") is { } body
                && FindValue(body, "ParentBody") == null) {
                foreach (XElement element in parentLink) {
                    if (FindValue(body, (string)element.Attribute("Name")) == null) {
                        body.Add(new XElement(element));
                    }
                }
            }
        }
        foreach (XElement entity in m_entities) {
            int id = (int)entity.Attribute("Id");
            if (!ids.Add(id)) {
                throw new InvalidDataException($"活动实体与本地玩家占用相同的 ID {id}。");
            }
            entityList.Add(new XElement(entity));
        }
    }

    static void RestoreValues(XElement target, XElement values) {
        if (values == null) {
            return;
        }
        XElement previous = FindValues(target, (string)values.Attribute("Name"));
        if (previous == null) {
            target.Add(new XElement(values));
        }
        else {
            previous.ReplaceWith(new XElement(values));
        }
    }

    static void AddPlayerIndex(HashSet<int> indices, XElement player) {
        if (int.TryParse((string)FindValue(player, "PlayerIndex")?.Attribute("Value"), NumberStyles.None, CultureInfo.InvariantCulture, out int index)) {
            indices.Add(index);
        }
    }

    static bool TryGetTargetId(string reference, out int id) {
        id = 0;
        ReadOnlySpan<char> span = reference.AsSpan();
        if (!span.StartsWith("id:", StringComparison.Ordinal)) {
            return false;
        }
        span = span[3..];
        int separator = span.IndexOf(':');
        return int.TryParse(separator < 0 ? span : span[..separator], NumberStyles.None, CultureInfo.InvariantCulture, out id);
    }

    static XElement FindValues(XElement parent, string name) => parent?.Elements("Values").FirstOrDefault(e => (string)e.Attribute("Name") == name);

    static XElement FindValue(XElement parent, string name) => parent?.Elements("Value").FirstOrDefault(e => (string)e.Attribute("Name") == name);
}
