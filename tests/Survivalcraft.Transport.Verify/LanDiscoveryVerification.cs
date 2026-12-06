using System.Net;
using System.Net.Sockets;
using Survivalcraft.Transport.Discovery;

static class LanDiscoveryVerification {
    static readonly LanAdvertisement s_expected = new(
        Guid.Parse("00112233-4455-6677-8899-aabbccddeeff"), 28888, "世界", "Host", 3, 8);
    static ReadOnlySpan<byte> LegacyProbe => "SCAPI-LAN-1.9.5.1?"u8;
    static ReadOnlySpan<byte> LegacyAdvertisement =>
        """{"Id":"00112233-4455-6677-8899-aabbccddeeff","Port":28888,"WorldName":"\u4E16\u754C","HostName":"Host","PlayerCount":3,"Capacity":8}"""u8;

    public static void Run() {
        VerifyProtocol();
        VerifyLoopback();
        Console.WriteLine("局域网发现验证通过，覆盖现有报文字节、UDP 回环、无效数据报和端口释放。");
    }

    static void VerifyProtocol() {
        Verify(LanDiscoveryProtocol.Probe.SequenceEqual(LegacyProbe), "探测报文字节应保持一致。");
        Verify(LanDiscoveryProtocol.WriteAdvertisement(s_expected).AsSpan().SequenceEqual(LegacyAdvertisement),
            "房间通告的 JSON 字节应保持一致。");
        Verify(LanDiscoveryProtocol.TryReadAdvertisement(LegacyAdvertisement, out LanAdvertisement? decoded) && decoded == s_expected,
            "应能读取现有房间通告。");
        Verify(!LanDiscoveryProtocol.TryReadAdvertisement("{"u8, out _), "应拒绝残缺 JSON。");
        Verify(!LanDiscoveryProtocol.TryReadAdvertisement("""{"Id":"00112233-4455-6677-8899-aabbccddeeff","Port":65536}"""u8, out _),
            "应拒绝非法端口和缺失名称。");
        Verify(!LanDiscoveryProtocol.TryReadAdvertisement(new byte[LanDiscoveryProtocol.MaxAdvertisementBytes + 1], out _),
            "应拒绝超出长度限制的通告。");
    }

    static void VerifyLoopback() {
        int port = FindFreeUdpPort();
        IPEndPoint hostEndPoint = new(IPAddress.Loopback, port);
        using LanDiscoveryTransport transport = new(port);
        transport.StartHosting();

        int snapshots = 0;
        LanAdvertisement CreateAdvertisement() {
            snapshots++;
            return s_expected;
        }

        transport.ReplyToProbes(CreateAdvertisement);
        Verify(snapshots == 0, "空帧无需读取房间快照。");

        using UdpClient visitor = new(new IPEndPoint(IPAddress.Loopback, 0));
        visitor.Send(ReadOnlySpan<byte>.Empty, hostEndPoint);
        visitor.Send(LegacyProbe, hostEndPoint);
        Verify(SpinWait.SpinUntil(() => {
            transport.ReplyToProbes(CreateAdvertisement);
            return visitor.Available > 0;
        }, TimeSpan.FromSeconds(3)), "零字节数据报后的有效探测应收到回复。");
        IPEndPoint? sender = null;
        byte[] reply = visitor.Receive(ref sender);
        Verify(snapshots == 1 && sender.Port == port && reply.AsSpan().SequenceEqual(LegacyAdvertisement),
            "应从发现端口回复一次当前房间快照。");
        transport.StopHosting();

        using UdpClient responder = new(hostEndPoint);
        responder.Client.ReceiveTimeout = 3000;
        transport.StartBrowsing();
        transport.SendProbe(IPAddress.Loopback);
        byte[] probe = responder.Receive(ref sender);
        Verify(probe.AsSpan().SequenceEqual(LegacyProbe), "浏览器应发送现有探测报文。");
        visitor.Send(LegacyAdvertisement, sender);
        responder.Send(ReadOnlySpan<byte>.Empty, sender);
        responder.Send(new byte[LanDiscoveryProtocol.MaxAdvertisementBytes + 1].AsSpan(), sender);
        responder.Send(LegacyAdvertisement, sender);

        LanDiscoveryReply[] results = new LanDiscoveryReply[2];
        int count = 0;
        Verify(SpinWait.SpinUntil(() => {
            count = transport.ReadAdvertisements(results);
            return count > 0;
        }, TimeSpan.FromSeconds(3)), "浏览器应收到有效通告。");
        Verify(count == 1 && results[0].Advertisement == s_expected && IPAddress.IsLoopback(results[0].Address),
            "浏览器应忽略错误来源端口和无效长度。");
        transport.StopBrowsing();
        Verify(!transport.IsBrowsing && transport.ReadAdvertisements(results) == 0, "关闭浏览应清理接收套接字。");
    }

    static int FindFreeUdpPort() {
        using UdpClient socket = new(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
    }

    static void Verify(bool condition, string message) {
        if (!condition) {
            throw new InvalidOperationException(message);
        }
    }
}
