using System.Buffers.Binary;
using System.IO.Pipelines;
using System.Net;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Survivalcraft.Transport;

sealed class RelayWebTransportBridge(IWebTransportSession session, IPEndPoint relayEndpoint, string roomCode) : IAsyncDisposable {
    const int MaximumFrameBytes = RelayMessageCodec.MaximumPayloadLength;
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
