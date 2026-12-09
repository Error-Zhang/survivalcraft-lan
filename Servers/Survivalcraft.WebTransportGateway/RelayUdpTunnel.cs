using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using LiteNetLib;
using LiteNetLib.Utils;
using Survivalcraft.Transport;
using Survivalcraft.Transport.LiteNetLib;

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
            CompleteWithError(new IOException($"中继连接断开：{disconnectInfo.Reason}"));
        }
    }

    public void OnConnectionRequest(ConnectionRequest request) { }
    public void OnNetworkError(IPEndPoint endPoint, SocketError socketError) =>
        CompleteWithError(new IOException($"中继网络错误：{socketError}"));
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

    void CompleteWithError(Exception error) {
        m_received.Writer.TryComplete(error);
        m_connected.TrySetException(error);
        m_joined.TrySetException(error);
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
