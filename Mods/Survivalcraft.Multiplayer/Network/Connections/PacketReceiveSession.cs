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
        return m_fragments.TryReceive(frame, 0, SettingsManager.NetworkChunkSize, Time.RealTime, out payload);
    }

    public void CleanupFragments(double now) => m_fragments?.Cleanup(now);

    public void DiscardFragments() => m_fragments = null;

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
