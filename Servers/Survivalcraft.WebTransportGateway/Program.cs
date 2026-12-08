using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using LiteNetLib;
using LiteNetLib.Utils;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using System.IO.Pipelines;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;

AppContext.SetSwitch("Microsoft.AspNetCore.Server.Kestrel.Experimental.WebTransportAndH3Datagrams", true);

GatewayOptions options = GatewayOptions.FromEnvironment();
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(server => {
    server.ListenAnyIP(options.Port, listen => {
        listen.UseHttps(options.CertificatePath, options.CertificatePassword);
        listen.Protocols = HttpProtocols.Http1AndHttp2AndHttp3;
    });
});

WebApplication app = builder.Build();
app.MapGet("/health", () => Results.Ok(new { status = "ok", relay = options.RelayEndpoint.ToString() }));
app.Run(async context => {
    if (!string.Equals(context.Request.Path, "/transport", StringComparison.Ordinal)) {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    IHttpWebTransportFeature feature = context.Features.GetRequiredFeature<IHttpWebTransportFeature>();
    if (!feature.IsWebTransportRequest) {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    if (!string.Equals(context.Request.Headers.Origin, options.AllowedOrigin, StringComparison.Ordinal)) {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    string? roomCode = context.Request.Query["room"].FirstOrDefault();
    if (string.IsNullOrWhiteSpace(roomCode)
        || roomCode.Length != 4
        || roomCode.Any(character => !char.IsAsciiLetterOrDigit(character))) {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync("缺少 room 参数。", context.RequestAborted);
        return;
    }

    IWebTransportSession session = await feature.AcceptAsync(context.RequestAborted);
    await using RelayWebTransportBridge bridge = new(session, options.RelayEndpoint, roomCode);
    await bridge.RunAsync(context.RequestAborted);
});

await app.RunAsync();

sealed record GatewayOptions(int Port, string CertificatePath, string CertificatePassword, string AllowedOrigin, IPEndPoint RelayEndpoint) {
    public static GatewayOptions FromEnvironment() {
        int port = ReadPort("SC_WEBTRANSPORT_PORT", 28901);
        string certificatePath = Required("SC_WEBTRANSPORT_CERTIFICATE");
        string certificatePassword = Environment.GetEnvironmentVariable("SC_WEBTRANSPORT_CERTIFICATE_PASSWORD") ?? string.Empty;
        string allowedOrigin = Required("SC_WEBTRANSPORT_ALLOWED_ORIGIN");
        string relayHost = Environment.GetEnvironmentVariable("SC_RELAY_HOST") ?? "127.0.0.1";
        int relayPort = ReadPort("SC_RELAY_PORT", 28888);
        IPAddress[] addresses = Dns.GetHostAddresses(relayHost);
        IPAddress address = addresses.FirstOrDefault(item => item.AddressFamily == AddressFamily.InterNetwork)
            ?? throw new InvalidOperationException($"中继地址没有可用的 IPv4 地址：{relayHost}");
        return new(port, certificatePath, certificatePassword, allowedOrigin, new IPEndPoint(address, relayPort));
    }

    static int ReadPort(string name, int fallback) {
        string? value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out int port) && port is >= 1 and <= ushort.MaxValue ? port : fallback;
    }

    static string Required(string name) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
        ? Environment.GetEnvironmentVariable(name)!
        : throw new InvalidOperationException($"缺少环境变量 {name}。");
}

sealed class RelayWebTransportBridge(IWebTransportSession session, IPEndPoint relayEndpoint, string roomCode) : IAsyncDisposable {
    const int MaximumFrameBytes = RelayFrameCodec.MaxPayloadLength + 128;
    readonly RelayUdpTunnel m_relay = new(relayEndpoint, roomCode);
    ConnectionContext? m_stream;

    public async Task RunAsync(CancellationToken cancellationToken) {
        try {
            await m_relay.ConnectAsync(cancellationToken);
            m_stream = await AcceptBidirectionalStreamAsync(cancellationToken);
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Task upload = ForwardBrowserToRelayAsync(linked.Token);
            Task download = ForwardRelayToBrowserAsync(linked.Token);
            await Task.WhenAny(upload, download);
            await linked.CancelAsync();
            await Task.WhenAll(IgnoreCancellation(upload), IgnoreCancellation(download));
        }
        finally {
            session.Abort(0);
        }
    }

    async Task<ConnectionContext> AcceptBidirectionalStreamAsync(CancellationToken cancellationToken) {
        while (await session.AcceptStreamAsync(cancellationToken) is { } stream) {
            IStreamDirectionFeature direction = stream.Features.GetRequiredFeature<IStreamDirectionFeature>();
            if (direction.CanRead && direction.CanWrite) {
                return stream;
            }
            await stream.DisposeAsync();
        }
        throw new EndOfStreamException("WebTransport 会话没有可用的双向流。");
    }

    async Task ForwardBrowserToRelayAsync(CancellationToken cancellationToken) {
        await using Stream input = m_stream!.Transport.Input.AsStream();
        byte[] lengthBuffer = new byte[sizeof(int)];
        while (await ReadExactlyAsync(input, lengthBuffer, cancellationToken)) {
            int length = BinaryPrimitives.ReadInt32LittleEndian(lengthBuffer);
            if (length is <= 0 or > MaximumFrameBytes) {
                throw new InvalidDataException("WebTransport 帧长度超出限制。");
            }
            byte[] frame = new byte[length];
            if (!await ReadExactlyAsync(input, frame, cancellationToken)) {
                throw new EndOfStreamException("WebTransport 帧提前结束。");
            }
            m_relay.SendPacket(frame);
        }
    }

    async Task ForwardRelayToBrowserAsync(CancellationToken cancellationToken) {
        PipeWriter output = m_stream!.Transport.Output;
        await foreach (byte[] frame in m_relay.ReadAllAsync(cancellationToken)) {
            if (frame.Length is <= 0 or > MaximumFrameBytes) {
                throw new InvalidDataException("中继帧长度超出限制。");
            }
            Span<byte> header = output.GetSpan(sizeof(int));
            BinaryPrimitives.WriteInt32LittleEndian(header, frame.Length);
            output.Advance(sizeof(int));
            frame.CopyTo(output.GetSpan(frame.Length));
            output.Advance(frame.Length);
            await output.FlushAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync() {
        if (m_stream != null) {
            await m_stream.DisposeAsync();
        }
        await m_relay.DisposeAsync();
    }

    static async Task<bool> ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken) {
        int offset = 0;
        while (offset < buffer.Length) {
            int read = await stream.ReadAsync(buffer.AsMemory(offset), cancellationToken);
            if (read == 0) {
                return false;
            }
            offset += read;
        }
        return true;
    }

    static async Task IgnoreCancellation(Task task) {
        try {
            await task;
        }
        catch (OperationCanceledException) {
        }
    }
}

sealed class RelayUdpTunnel(IPEndPoint endpoint, string roomCode) : INetEventListener, IAsyncDisposable {
    LiteNetEndpoint? m_transport;
    readonly Channel<byte[]> m_received = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(256) {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true,
        SingleWriter = true
    });
    readonly TaskCompletionSource<NetPeer> m_connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource m_joined = new(TaskCreationOptions.RunContinuationsAsynchronously);
    NetPeer? m_peer;
    CancellationTokenSource? m_pollCancellation;
    Task? m_pollTask;

    public async Task ConnectAsync(CancellationToken cancellationToken) {
        LiteNetEndpoint transport = m_transport = new(this, RelayFrameCodec.ChannelsCount, 10000, maxConnectAttempts: 6);
        if (!transport.TryStart()) {
            throw new InvalidOperationException("无法启动 WebTransport 网关的 UDP 中继端点。");
        }
        m_pollCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        m_pollTask = PollAsync(transport, m_pollCancellation.Token);
        transport.Connect(endpoint, RelayFrameCodec.ConnectionKey);
        m_peer = await m_connected.Task.WaitAsync(cancellationToken);
        byte[] joinBody = RelayMessageCodec.EncodeString(roomCode, RelayMessageCodec.MaximumRoomCodeBytes);
        SendRelayFrame(RelayMessageType.JoinRoom, joinBody);
        await m_joined.Task.WaitAsync(cancellationToken);
    }

    public void SendPacket(ReadOnlyMemory<byte> frame) {
        SendRelayFrame(RelayMessageType.DataToHost, RelayMessageCodec.EncodePayload(frame.Span));
    }

    void SendRelayFrame(RelayMessageType type, ReadOnlySpan<byte> body) {
        NetPeer peer = m_peer ?? throw new InvalidOperationException("中继 UDP 尚未连接。");
        byte[] encoded = RelayMessageCodec.EncodeFrame(type, body);
        NetDataWriter writer = new();
        writer.Put(encoded);
        peer.Send(writer, 0, DeliveryMethod.ReliableOrdered);
    }

    public IAsyncEnumerable<byte[]> ReadAllAsync(CancellationToken cancellationToken) => m_received.Reader.ReadAllAsync(cancellationToken);

    public void OnPeerConnected(NetPeer peer) {
        m_peer = peer;
        m_connected.TrySetResult(peer);
    }

    public void OnNetworkReceive(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod) {
        if (ReferenceEquals(peer, m_peer)) {
            if (!RelayFrameCodec.TryReadFrame(reader.GetRemainingBytesSpan(), out RelayMessageType type, out ReadOnlySpan<byte> body)) {
                return;
            }
            if (type == RelayMessageType.JoinAccepted) {
                m_joined.TrySetResult();
            }
            else if (type == RelayMessageType.JoinRejected) {
                m_joined.TrySetException(new InvalidOperationException("中继房间拒绝了 WebTransport 客户端。"));
            }
            else if (type == RelayMessageType.DataToPeer
                && RelayMessageCodec.TryReadPayload(body, out ReadOnlySpan<byte> payload, out _)) {
                if (!m_received.Writer.TryWrite(payload.ToArray())) {
                    m_received.Writer.TryComplete(new IOException("WebTransport 网关的中继发送队列已满。"));
                    peer.Disconnect();
                }
            }
        }
    }

    public void OnPeerDisconnected(NetPeer peer, DisconnectInfo disconnectInfo) {
        if (ReferenceEquals(peer, m_peer)) {
            m_received.Writer.TryComplete(new IOException($"中继连接断开：{disconnectInfo.Reason}"));
            m_connected.TrySetException(new IOException($"中继连接断开：{disconnectInfo.Reason}"));
            m_joined.TrySetException(new IOException($"中继连接断开：{disconnectInfo.Reason}"));
        }
    }

    public void OnConnectionRequest(ConnectionRequest request) { }
    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) => m_connected.TrySetException(new IOException($"中继网络错误：{socketError}"));
    public void OnNetworkLatencyUpdate(NetPeer peer, int latency) { }
    public void OnNetworkReceiveUnconnected(IPEndPoint remoteEndPoint, NetPacketReader reader, UnconnectedMessageType messageType) { }

    public async ValueTask DisposeAsync() {
        m_pollCancellation?.Cancel();
        if (m_pollTask != null) {
            try {
                await m_pollTask;
            }
            catch (OperationCanceledException) {
            }
        }
        m_received.Writer.TryComplete();
        m_pollCancellation?.Dispose();
    }

    async Task PollAsync(LiteNetEndpoint transport, CancellationToken cancellationToken) {
        try {
            while (!cancellationToken.IsCancellationRequested) {
                transport.PollEvents();
                await Task.Delay(10, cancellationToken);
            }
        }
        finally {
            transport.Stop(flushDisconnectEvents: false);
        }
    }

}
