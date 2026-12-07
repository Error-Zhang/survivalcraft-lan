using System;
using System.Linq;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game.Network;

public class ConnectPacket : Packet {
    public override byte ID => (byte)PacketType.VersionedConnectInfo;

    // 局域网直连在传输握手时匹配游戏协议，中继由此数据包检查。
    internal const string LanConnectionKey = "scapi-world-" + NetworkProtocol.Version;
    string m_protocolVersion = NetworkProtocol.Version;

    public Guid playerGuid;
    public ConnectPacket() {
    }

    public ConnectPacket(Guid guid) {
        playerGuid = guid;
    }

    public override void Serialize(PacketSerializer serializer) {
        serializer.Value(ref m_protocolVersion);
        serializer.Value(ref playerGuid);
    }

    public override void Handle(bool isServer) {
        if (!isServer || From is not { NetworkState: NetworkState.NotConnected } session || GameManager.Project is not Project project) {
            return;
        }

        if (m_protocolVersion != NetworkProtocol.Version) {
            NetworkManager.Queue(new ProjectPacket([]) { To = session });
            Log.Warning($"联机协议版本不匹配。客户端为 {m_protocolVersion}，主机为 {NetworkProtocol.Version}。");
            return;
        }

        if (playerGuid != Guid.Empty && NetworkManager.ServerSessions.Any(active => active != null && active != session && active.NetworkGuid == playerGuid)) {
            (NetworkManager.NetworkServer as NetworkServer)?.Disconnect(session);
            Log.Warning($"拒绝重复网络 GUID {playerGuid}。该玩家已经在游戏中。");
            return;
        }

        session.NetworkGuid = playerGuid;
        session.NetworkState = NetworkState.Connected;
        SubsystemNetwork subsystemNetwork = project.FindSubsystem<SubsystemNetwork>(throwOnError: true);
        if (subsystemNetwork.MakePlayerOnline(session.NetworkGuid, out PlayerData playerData)) {
            session.PlayerIndex = playerData.PlayerIndex;
            NetworkManager.Queue(new PlayerAddPacket(playerData) { Except = session });
            NetworkManager.Queue(new IndexPacket(session.PlayerIndex) { To = session });
        }
        NetworkManager.Queue(new ProjectPacket(GetNowProject(project)) { To = session });
    }

    public static byte[] GetNowProject(Project project) {
        SubsystemNetwork network = project.FindSubsystem<SubsystemNetwork>();
        foreach (PlayerData player in project.FindSubsystem<SubsystemPlayers>(true).PlayersData) {
            network?.PlayerColors.EnsurePlayer(player);
        }
        ValuesDictionary rootNode = new();
        // 主机的方块编号随子系统数据发送。实体等客户端加载世界后再同步。
        project.SaveSubsystems().Save(rootNode);
        return rootNode.ToMessagePack();
    }
}

