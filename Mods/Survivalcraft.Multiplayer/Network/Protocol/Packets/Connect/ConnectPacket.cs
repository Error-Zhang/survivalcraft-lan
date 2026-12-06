using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Engine;
using GameEntitySystem;
using Silk.NET.OpenXR;
using TemplatesDatabase;

namespace Game.Network;

public class ConnectPacket : Packet {
    public override byte ID => (byte)PacketType.VersionedConnectInfo;

    // 局域网直连使用游戏版本，中继传输使用独立的连接键。
    internal const string LanConnectionKey = "scapi-world-" + WorldsManager.ProjectFormatVersion;
    string m_worldFormatVersion = WorldsManager.ProjectFormatVersion;

    public Guid playerGuid;
    public ConnectPacket() {
    }

    public ConnectPacket(Guid guid) {
        playerGuid = guid;
    }

    public override void Serialize(PacketSerializer serializer) {
        serializer.Value(ref m_worldFormatVersion);
        serializer.Value(ref playerGuid);
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            if (From == null) {
                return;
            }

            if (m_worldFormatVersion != WorldsManager.ProjectFormatVersion) {
                NetworkManager.Queue(new ProjectPacket([]) { To = From });
                Log.Warning($"联机地形版本不匹配。客户端为 {m_worldFormatVersion}，主机为 {WorldsManager.ProjectFormatVersion}。");
                return;
            }

            var existing = NetworkManager.ServerSessions
                .FirstOrDefault(s => s != null && s != From && s.NetworkGuid == playerGuid);
            if (playerGuid != Guid.Empty && existing != null) {
                const string reason = "该 GUID 已经在游戏中，禁止重复进入。";
                (NetworkManager.NetworkServer as NetworkServer)?.Disconnect(From);
                existing.NetworkState = NetworkState.NotConnected; // 断开已有会话
                From.NetworkState = NetworkState.NotConnected;     // 同时拒绝当前连接
                Log.Warning($"Rejected duplicate network GUID: {playerGuid}");
                return;
            }

            // 前置拦截如校验黑名单
            From.NetworkGuid = playerGuid;
            if (From.NetworkState == NetworkState.NotConnected) {
                From.NetworkState = NetworkState.Connected;
            }
            SubsystemNetwork subsystemNetwork = GameManager.Project.FindSubsystem<SubsystemNetwork>();
            if (subsystemNetwork.MakePlayerOnline(From.NetworkGuid, out PlayerData playerData)) {
                From.PlayerIndex = playerData.PlayerIndex;
                NetworkManager.Queue(new PlayerAddPacket(playerData) { Except = From });
                NetworkManager.Queue(new IndexPacket(From.PlayerIndex) { To = From });
            }
            byte[] data = GetNowProject(GameManager.Project);
            NetworkManager.Queue(new ProjectPacket(data) { To = From });
        }
    }

    public static byte[] GetNowProject(Project project) {
        SubsystemNetwork network = project.FindSubsystem<SubsystemNetwork>();
        foreach (PlayerData player in project.FindSubsystem<SubsystemPlayers>(true).PlayersData) {
            network?.PlayerColors.EnsurePlayer(player);
        }
        ProjectData projectData = new ProjectData {
            NextEntityID = project.NextEntityID,
            ValuesDictionary = new ValuesDictionary {
                DatabaseObject = project.m_projectTemplate
            }
        };
        // 方块管理子系统随世界数据发送主机分配的方块编号。
        foreach (Subsystem subsystem in project.Subsystems) {
            ValuesDictionary valuesDictionary = new ValuesDictionary();
            subsystem.Save(valuesDictionary);
            if (valuesDictionary.Count > 0) {
                projectData.ValuesDictionary.SetValue(subsystem.ValuesDictionary.DatabaseObject.Name, valuesDictionary);
            }
        }
        ValuesDictionary rootNode = new ValuesDictionary();
        projectData.Save(rootNode);
        return rootNode.ToMessagePack();
    }
}

