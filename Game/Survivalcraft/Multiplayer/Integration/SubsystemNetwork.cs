using System;
using System.Collections.Generic;
using Engine;
using GameEntitySystem;
using Survivalcraft.Multiplayer;
using TemplatesDatabase;

namespace Game.Network;

[SubsystemTemplate("Network")]
public partial class SubsystemNetwork : Subsystem {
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

    public bool MakePlayerOnline(Guid guid, out PlayerData playerData) {
        playerData = null;
        if (NetworkManager.IsClientRunning || !CheckPlayerDataExists(guid, out string entityFilePath)) {
            return false;
        }

        ValuesDictionary savedPlayer = LoadSavedPlayerDictionary(entityFilePath).GetValue<ValuesDictionary>("Data")
            ?? throw new InvalidDataException("离线玩家存档没有有效的玩家数据。");
        PlayerData candidate = new(Project);
        bool activatedSnapshot = false;
        try {
            candidate.Load(savedPlayer);
            activatedSnapshot = GameRuntimeServices.ForProject(Project)?.LocalPlayerSnapshots?.ActivatePlayer(candidate.PlayerIndex) == true;
            RemoveStalePlayerData(candidate.PlayerIndex);
            m_subsystemPlayers.AddPlayerData(candidate, true);
            PlayerColors.EnsurePlayer(candidate);
            candidate.WaitEntityAdded();
        }
        catch (Exception error) {
            if (!m_subsystemPlayers.PlayersData.Contains(candidate)) {
                if (activatedSnapshot) {
                    GameRuntimeServices.ForProject(Project)?.LocalPlayerSnapshots?.DeactivatePlayer(candidate.PlayerIndex);
                }
                DisposeUnpublishedPlayer(candidate, error);
            }
            throw;
        }
        playerData = candidate;
        return true;
    }

    public bool MakePlayerEntityOnline(ClientSession session, out Entity entity) {
        entity = null;
        if (session == null
            || session.PlayerIndex < 0
            || NetworkManager.IsClientRunning
            || !CheckPlayerDataExists(session.NetworkGuid, out string entityFilePath)) {
            return false;
        }

        PlayerData playerData = m_subsystemPlayers.FindPlayerData(player => player.PlayerIndex == session.PlayerIndex);
        if (playerData == null || playerData.ComponentPlayer != null) {
            return false;
        }

        ValuesDictionary dict = LoadSavedPlayerDictionary(entityFilePath);
        EntityData data = new(Project.GameDatabase, dict.GetValue<ValuesDictionary>("Entity"));
        if (data.ValuesDictionary.TryGetValue("Player", out ValuesDictionary playerValues)) {
            playerValues.SetValue("PlayerIndex", playerData.PlayerIndex);
        }
        // 由当前世界分配新编号，避免使用保存时的历史身份加载组件。
        Entity candidate = Project.CreateEntity(data.ValuesDictionary);
        try {
            Project.AttachEntities([candidate], fireAddedEvents: true);
        }
        catch (Exception error) {
            // 挂接事件可能在实体已加入项目后失败，此时仍由项目持有实体。
            if (!candidate.IsAddedToProject) {
                DisposeUnpublishedPlayer(candidate, error);
            }
            throw;
        }
        if (!candidate.IsAddedToProject) {
            candidate.Dispose();
            return false;
        }
        entity = candidate;
        return true;
    }

    static void DisposeUnpublishedPlayer(IDisposable candidate, Exception reason) {
        try {
            candidate.Dispose();
        }
        catch (Exception cleanupError) {
            throw new AggregateException(reason, cleanupError);
        }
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

}
