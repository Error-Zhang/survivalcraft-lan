using System.Net;
using LiteNetLib;

namespace Survivalcraft.Transport.LiteNetLib;

public sealed class LiteNetEndpoint(
    INetEventListener listener,
    byte channels,
    int disconnectTimeout,
    int? maxConnectAttempts = null,
    bool unconnectedMessagesEnabled = false,
    bool reuseAddress = false,
    int? updateTime = null
) {
    private NetManager? m_manager;

    public bool IsRunning => m_manager?.IsRunning == true;
    public bool ShutdownRequested { get; private set; }
    public int LocalPort => m_manager?.LocalPort ?? 0;
    public int Generation { get; private set; }

    public bool TryStart(int port = 0) {
        if (m_manager != null) {
            return false;
        }

        NetManager manager = new(listener) {
            ChannelsCount = channels,
            DisconnectTimeout = disconnectTimeout,
            UnconnectedMessagesEnabled = unconnectedMessagesEnabled,
            ReuseAddress = reuseAddress
        };
        if (maxConnectAttempts is int attempts) {
            manager.MaxConnectAttempts = attempts;
        }
        if (updateTime is int interval) {
            manager.UpdateTime = interval;
        }
        if (!manager.Start(port)) {
            return false;
        }

        m_manager = manager;
        ShutdownRequested = false;
        Generation++;
        return true;
    }

    public void Connect(IPEndPoint address, string key) {
        NetManager manager = m_manager ?? throw new InvalidOperationException("传输端点尚未启动。");
        manager.Connect(address, key);
    }

    public void Disconnect(NetPeer peer) => m_manager?.DisconnectPeer(peer);

    public void PollEvents() => m_manager?.PollEvents();

    public void Stop(bool flushDisconnectEvents = true) {
        if (ShutdownRequested) {
            return;
        }
        ShutdownRequested = true;
        NetManager? manager = m_manager;
        if (manager == null) {
            return;
        }

        try {
            if (flushDisconnectEvents) {
                // 上层依赖主动断开产生的回调清理当前会话。
                manager.DisconnectAll();
                manager.PollEvents();
            }
        }
        finally {
            manager.Stop(true);
            m_manager = null;
        }
    }
}
