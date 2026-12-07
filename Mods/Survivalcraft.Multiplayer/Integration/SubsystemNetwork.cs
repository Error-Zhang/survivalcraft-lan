using System;
using System.Collections.Generic;
using System.Text;
using Engine;
using GameEntitySystem;
using Survivalcraft.Multiplayer;
using TemplatesDatabase;

namespace Game.Network;

public class SubsystemNetwork : Subsystem {
    public SubsystemPlayers m_subsystemPlayers;
    public SubsystemTerrain m_subsystemTerrain;
    public SubsystemGameInfo m_subsystemGameInfo;
    internal MapPlayerColors PlayerColors { get; private set; }

    private Guid m_legacyMapWorldId;
    private ValuesDictionary m_legacyMapPins;

    public override void Load(ValuesDictionary valuesDictionary) {
        m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
        m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
        m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
        PlayerColors = new MapPlayerColors(valuesDictionary.GetValue("NextMapColor", 0));
        // Preserve existing world map data when an older save is saved again.
        m_legacyMapWorldId = valuesDictionary.GetValue("MapWorldId", Guid.Empty);
        m_legacyMapPins = valuesDictionary.GetValue<ValuesDictionary>("MapPins", null);
    }

    public override void Save(ValuesDictionary valuesDictionary) {
        valuesDictionary.SetValue("NextMapColor", PlayerColors.NextColor);
        if (m_legacyMapWorldId != Guid.Empty) {
            valuesDictionary.SetValue("MapWorldId", m_legacyMapWorldId);
        }
        if (m_legacyMapPins != null) {
            valuesDictionary.SetValue("MapPins", m_legacyMapPins);
        }
    }

    public void MakeAllPlayersOffline() => 
        NetworkManager.ServerSessions.ToList().ForEach(MakePlayerOffline);

    public void MakePlayerOffline(ClientSession session) {
        if (session == null || session.PlayerIndex < 0) {
            return;
        }
        int index = session.PlayerIndex;
        Guid guid = session.NetworkGuid;
        var pd = m_subsystemPlayers.m_playersData.Find(p => p.PlayerIndex == index);
        if (pd != null) {
            // 广播 "离开游戏" 系统消息（仅服务端）；房主未以客户端身份加入时本地回显。
            string leaveName = string.IsNullOrEmpty(pd.Name) ? $"Player {index}" : pd.Name;
            NetworkManager.Queue(new ChatMessagePacket(ChatMessageType.Leave, index, leaveName, string.Empty));
            if (!NetworkManager.IsClientRunning) {
                Survivalcraft.Multiplayer.ChatManager.Add(ChatMessageType.Leave, index, leaveName, string.Empty);
            }
            var updater = m_subsystemTerrain.TerrainUpdater;
            updater?.RemovePlayerChunkSendState(pd.PlayerIndex);
            if (!NetworkManager.IsClientRunning) {
                if (pd.ComponentPlayer is { } player) {
                    SavePlayerEntity(player, guid);
                }
                else if (m_subsystemPlayers.m_offlinePlayerEntities.TryGetValue(pd.PlayerIndex, out EntityData savedEntity)) {
                    // 已保存的玩家实体直接写入文件。历史实体编号不会参与修改活动索引。
                    TryWritePlayerEntity(savedEntity, pd, guid);
                }
            }
            m_subsystemPlayers.m_offlinePlayerEntities.Remove(pd.PlayerIndex);
            m_subsystemPlayers.RemovePlayerData(pd, true);
        }
    }

    public bool CheckPlayerDataExists(Guid guid, out string entityFilePath) {
        var entityFileDir = Storage.CombinePaths(m_subsystemGameInfo.DirectoryName, $"PlayerEntities/");
        entityFilePath = Storage.CombinePaths(entityFileDir, $"{guid}.json");
        if (!Storage.FileExists(entityFilePath)) {
            entityFilePath = Storage.CombinePaths(entityFileDir, $"{guid}.dat");
        }
        return Storage.FileExists(entityFilePath);
    }

    public bool MakePlayerOnline(Guid guid, out PlayerData playerData) {
        if (CheckPlayerDataExists(guid, out string entityFilePath) && !NetworkManager.IsClientRunning) {
            playerData = new PlayerData(Project);
            ValuesDictionary dict = LoadSavedPlayerDictionary(entityFilePath);
            playerData.Load(dict.GetValue<ValuesDictionary>("Data"));
            RemoveStalePlayerData(playerData.PlayerIndex);
            m_subsystemPlayers.AddPlayerData(playerData, true);
            PlayerColors.EnsurePlayer(playerData);
            playerData.WaitEntityAdded();
            return true;
        }

        playerData = null;
        return false;
    }

    public bool MakePlayerEntityOnline(ClientSession session, out Entity entity) {
        entity = null;
        if (session == null
            || session.PlayerIndex < 0
            || NetworkManager.IsClientRunning
            || !CheckPlayerDataExists(session.NetworkGuid, out string entityFilePath)) {
            return false;
        }

        PlayerData playerData = session.GetPlayerData();
        if (playerData == null || playerData.ComponentPlayer != null) {
            return false;
        }

        ValuesDictionary dict = LoadSavedPlayerDictionary(entityFilePath);
        EntityData data = new(Project.GameDatabase, dict.GetValue<ValuesDictionary>("Entity"));
        // 由当前世界分配新编号，避免使用保存时的历史身份加载组件。
        entity = Project.CreateEntity(data.ValuesDictionary);
        Project.AttachEntities([entity], fireAddedEvents: true);
        return true;
    }

    public ValuesDictionary LoadSavedPlayerDictionary(string entityFilePath) {
        ValuesDictionary dict = new ValuesDictionary();
        using (Stream s = Storage.OpenFile(entityFilePath, OpenFileMode.Read)) {
            if (entityFilePath.EndsWith(".json")) {
                StreamReader reader = new StreamReader(s);
                string jsonText = reader.ReadToEnd();
                reader.Dispose();
                dict.ApplyOverridesUseJson(jsonText, out byte[] data);
            }
            else if (entityFilePath.EndsWith(".dat")) {
                byte[] d = new byte[s.Length];
                s.ReadExactly(d, 0, d.Length);
                dict.ApplyOverridesUseMessagePack(d);
            }
        }
        return dict;
    }

    public void RemoveStalePlayerData(int playerIndex) {
        if (playerIndex < 0) {
            return;
        }
        List<PlayerData> stalePlayers = m_subsystemPlayers.m_playersData
            .Where(playerData => playerData.PlayerIndex == playerIndex
                && !playerData.IsMainPlayer
                && !NetworkManager.ServerSessions.Any(session => session.PlayerIndex == playerData.PlayerIndex))
            .ToList();
        foreach (PlayerData playerData in stalePlayers) {
            int stalePlayerIndex = playerData.PlayerIndex;
            Log.Warning($"Removing stale network player data. PlayerIndex={stalePlayerIndex}, Name={playerData.Name}");
            if (m_subsystemPlayers.m_offlinePlayerEntities.ContainsKey(stalePlayerIndex)) {
                m_subsystemPlayers.m_offlinePlayerEntities.Remove(stalePlayerIndex);
            }
            m_subsystemPlayers.RemovePlayerData(playerData, true);
        }
    }

    public virtual void SavePlayerEntity(ComponentPlayer componentPlayer, Guid guid) {
        try {
            EntityData data = Project.SaveEntities([componentPlayer.Entity]).EntitiesData[0];
            WritePlayerEntity(data, componentPlayer.PlayerData, guid);
        }
        catch (Exception e) {
            Log.Warning($"保存玩家 {guid} 失败。{e.Message}");
        }
    }

    void TryWritePlayerEntity(EntityData entity, PlayerData player, Guid guid) {
        try {
            WritePlayerEntity(entity, player, guid);
        }
        catch (Exception error) {
            Log.Warning($"保存玩家 {guid} 失败。{error.Message}");
        }
    }

    void WritePlayerEntity(EntityData entity, PlayerData player, Guid guid) {
        ValuesDictionary entityValues = new();
        ValuesDictionary playerValues = new();
        entity.Save(entityValues);
        player.Save(playerValues);
        ValuesDictionary snapshot = new() { { "Entity", entityValues }, { "Data", playerValues } };
        string directory = Storage.CombinePaths(m_subsystemGameInfo.DirectoryName, "PlayerEntities");
        Storage.CreateDirectory(directory);
        string destination = Storage.CombinePaths(directory, $"{guid}.json");
        string pending = $"{destination}.{Guid.NewGuid():N}.tmp";
        try {
            Storage.WriteAllText(pending, snapshot.ToJsonText());
            Storage.MoveFile(pending, destination);
        }
        finally {
            Storage.TryDeleteFile(pending);
        }
    }
}
