using Engine;
using Survivalcraft.Transport;

namespace Game.Network;

internal sealed class PacketReceiveSession : ClientSession {
    static readonly TimeSpan s_idleTimeout = TimeSpan.FromSeconds(15);
    static readonly TimeSpan s_cleanupInterval = TimeSpan.FromSeconds(1);

    PacketReassembler<byte> m_fragments;

    public bool TryReassemble(ReadOnlySpan<byte> frame, out byte[] payload) {
        // 组包器只属于当前会话，每个消息编号在该会话内独立组装。
        m_fragments ??= new PacketReassembler<byte>(s_idleTimeout, s_cleanupInterval);
        return m_fragments.TryReceive(frame, 0, GameRuntimeServices.Application.ServerRuntimeOptions.NetworkChunkSize, Time.RealTime, out payload);
    }

    public void CleanupFragments(double now) => m_fragments?.Cleanup(now);

    public void DiscardFragments() => m_fragments = null;

    public void RetireServerSession() {
        Revoke();
        CompleteServerRetirement(GameManager.Project?.FindSubsystem<SubsystemNetwork>());
    }

    public static void RetireServerSessions<TId>(ConnectionRegistry<TId, PacketReceiveSession> sessions) where TId : notnull {
        if (sessions.Connections.Count == 0) {
            return;
        }
        PacketReceiveSession[] retired = sessions.Connections.ToArray();
        sessions.Clear();
        // 离线回调可能同步发包或再次关闭连接，对外先撤销本端的全部会话。
        foreach (PacketReceiveSession session in retired) {
            session.Revoke();
        }
        SubsystemNetwork network = GameManager.Project?.FindSubsystem<SubsystemNetwork>();
        foreach (PacketReceiveSession session in retired) {
            session.CompleteServerRetirement(network);
        }
    }

    void Revoke() {
        NetworkState = NetworkState.NotConnected;
        DiscardFragments();
    }

    void CompleteServerRetirement(SubsystemNetwork network) {
        PlayerBodyUpdatePacket.RemoveSnapshotsForSession(this);
        PlayerBodyUpdatePacket.RemoveSnapshotsForPlayer(PlayerIndex);
        EntityBodyUpdatePacket.RemoveSnapshotsForSession(this);
        NetworkDigConfirmationRuntime.RemovePendingForPlayer(PlayerIndex);
        RequestSkinPacket.RemovePendingSession(this);
        try {
            network?.MakePlayerOffline(this);
        }
        catch (Exception error) {
            Log.Error($"关闭玩家会话 {PlayerIndex} 时离线处理失败：{error}");
        }
    }

    public void DispatchClientPackets(List<Packet> packets) {
        foreach (Packet packet in packets) {
            // 上一个包的回调可能同步断开连接或切换当前客户端。
            if (!ReferenceEquals(NetworkManager.MySession, this)) {
                break;
            }
            if (packet.MinNeedState < NetworkState.ProjectLoaded || GameManager.Project != null) {
                packet.From = this;
                packet.Handle(false);
            }
        }
    }

    public static void CleanupSessions(IReadOnlyCollection<PacketReceiveSession> sessions, ref double lastCleanupTime) {
        double now = Time.RealTime;
        if (now - lastCleanupTime < s_cleanupInterval.TotalSeconds) {
            return;
        }

        lastCleanupTime = now;
        foreach (PacketReceiveSession session in sessions) {
            session.CleanupFragments(now);
        }
    }
}
