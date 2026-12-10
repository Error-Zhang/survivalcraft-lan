using System.Net;
using System.Net.Sockets;

namespace Survivalcraft.Transport.Discovery;

public readonly record struct LanDiscoveryReply(LanAdvertisement Advertisement, IPAddress Address);

public sealed class LanDiscoveryTransport : IDisposable {
    public const int MaxPacketsPerUpdate = 16;

    readonly int m_discoveryPort;
    UdpClient? m_host;
    UdpClient? m_browser;

    public bool IsBrowsing => m_browser != null;

    public LanDiscoveryTransport(int discoveryPort = LanDiscoveryProtocol.DefaultPort) {
        ArgumentOutOfRangeException.ThrowIfLessThan(discoveryPort, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(discoveryPort, IPEndPoint.MaxPort);
        m_discoveryPort = discoveryPort;
    }

    public void StartHosting() {
        StopHosting();
        m_host = new UdpClient(new IPEndPoint(IPAddress.Any, m_discoveryPort));
    }

    public void StopHosting() {
        m_host?.Dispose();
        m_host = null;
    }

    public void StartBrowsing() {
        StopBrowsing();
        UdpClient socket = new(new IPEndPoint(IPAddress.Any, 0));
        try {
            socket.EnableBroadcast = true;
            m_browser = socket;
        }
        catch {
            socket.Dispose();
            throw;
        }
    }

    public void StopBrowsing() {
        m_browser?.Dispose();
        m_browser = null;
    }

    public void SendProbe(IPAddress address) {
        try {
            m_browser?.Send(LanDiscoveryProtocol.Probe, new IPEndPoint(address, m_discoveryPort));
        }
        catch (SocketException) {
            // 某些网络接口不支持广播，仍可使用其他地址探测。
        }
    }

    public void ReplyToProbes(Func<LanAdvertisement?> createAdvertisement) {
        UdpClient? host = m_host;
        if (host == null) {
            return;
        }

        bool prepared = false;
        byte[]? response = null;
        IPEndPoint? sender = null;
        // 以可读状态为准，防止队首的零字节数据报阻塞后续探测。
        for (int i = 0; i < MaxPacketsPerUpdate && host.Client.Poll(0, SelectMode.SelectRead); i++) {
            byte[] request = host.Receive(ref sender);
            if (!request.AsSpan().SequenceEqual(LanDiscoveryProtocol.Probe)) {
                continue;
            }
            if (!prepared) {
                LanAdvertisement? advertisement = createAdvertisement();
                if (advertisement != null) {
                    response = LanDiscoveryProtocol.WriteAdvertisement(advertisement);
                }
                prepared = true;
            }
            if (response != null) {
                try {
                    host.Send(response.AsSpan(), sender);
                }
                catch (Exception error) when (error is SocketException or ObjectDisposedException) {
                    // 网络接口或探测端口可能在轮询期间关闭，继续处理其他探测请求。
                }
            }
        }
    }

    public int ReadAdvertisements(Span<LanDiscoveryReply> replies) {
        UdpClient? browser = m_browser;
        if (browser == null) {
            return 0;
        }

        int count = 0;
        IPEndPoint? sender = null;
        try {
            for (int i = 0; i < MaxPacketsPerUpdate && count < replies.Length && browser.Client.Poll(0, SelectMode.SelectRead); i++) {
                byte[] response = browser.Receive(ref sender);
                if (sender.Port == m_discoveryPort && LanDiscoveryProtocol.TryReadAdvertisement(response, out LanAdvertisement? advertisement)) {
                    replies[count++] = new(advertisement, sender.Address);
                }
            }
        }
        catch (SocketException) {
            // 探测期间房间随时可能关闭，保留已收到的通告。
        }
        return count;
    }

    public void Dispose() {
        StopBrowsing();
        StopHosting();
    }
}
