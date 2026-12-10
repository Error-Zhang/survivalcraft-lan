using System.Buffers.Binary;
using System.Text;

namespace Survivalcraft.Transport;

/// <summary>
/// 中继控制帧和数据帧的无宿主线格式编解码。
/// UDP 与 WebTransport 适配器都只处理传输载体，消息字节由这里统一生成和解析。
/// </summary>
public static class RelayMessageCodec {
    public const int MaximumRoomCodeBytes = 16;
    public const int MaximumStringBytes = ushort.MaxValue - 1;
    public const int MaximumPayloadLength = ushort.MaxValue;

    static readonly UTF8Encoding s_strictUtf8 = new(false, true);

    public static byte[] EncodeFrame(RelayMessageType type, ReadOnlySpan<byte> body) {
        byte[] frame = new byte[RelayFrameCodec.HeaderSize + body.Length];
        if (!RelayFrameCodec.TryWriteHeader(frame, type)) {
            throw new InvalidOperationException("中继帧头空间不足。");
        }
        body.CopyTo(frame.AsSpan(RelayFrameCodec.HeaderSize));
        return frame;
    }

    public static byte[] EncodeString(string value, int maximumBytes = MaximumStringBytes) {
        ArgumentNullException.ThrowIfNull(value);
        byte[] utf8 = s_strictUtf8.GetBytes(value);
        if (utf8.Length > maximumBytes || utf8.Length >= ushort.MaxValue) {
            throw new ArgumentOutOfRangeException(nameof(value), "中继字符串超过长度限制。");
        }

        byte[] encoded = new byte[sizeof(ushort) + utf8.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(encoded, (ushort)(utf8.Length + 1));
        utf8.CopyTo(encoded.AsSpan(sizeof(ushort)));
        return encoded;
    }

    public static bool TryReadString(
        ReadOnlySpan<byte> source,
        out string value,
        out int consumed,
        int maximumBytes = MaximumStringBytes) {
        value = string.Empty;
        consumed = 0;
        if (source.Length < sizeof(ushort)) {
            return false;
        }

        int encodedLength = BinaryPrimitives.ReadUInt16LittleEndian(source);
        int byteLength = encodedLength - 1;
        if (encodedLength <= 0 || byteLength > maximumBytes || source.Length - sizeof(ushort) < byteLength) {
            return false;
        }

        try {
            value = s_strictUtf8.GetString(source.Slice(sizeof(ushort), byteLength));
        }
        catch (DecoderFallbackException) {
            return false;
        }
        consumed = sizeof(ushort) + byteLength;
        return true;
    }

    public static byte[] EncodePayload(ReadOnlySpan<byte> payload) {
        if (payload.Length > RelayFrameCodec.MaxPayloadLength || payload.Length > MaximumPayloadLength) {
            throw new ArgumentOutOfRangeException(nameof(payload), "中继数据载荷超过长度限制。");
        }

        byte[] encoded = new byte[sizeof(ushort) + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(encoded, (ushort)payload.Length);
        payload.CopyTo(encoded.AsSpan(sizeof(ushort)));
        return encoded;
    }

    public static bool TryReadPayload(ReadOnlySpan<byte> source, out ReadOnlySpan<byte> payload, out int consumed) {
        payload = default;
        consumed = 0;
        if (source.Length < sizeof(ushort)) {
            return false;
        }

        int length = BinaryPrimitives.ReadUInt16LittleEndian(source);
        if (length > RelayFrameCodec.MaxPayloadLength || length > MaximumPayloadLength
            || source.Length - sizeof(ushort) < length) {
            return false;
        }

        payload = source.Slice(sizeof(ushort), length);
        consumed = sizeof(ushort) + length;
        return true;
    }

    public static byte[] EncodePeerPayload(int connectionId, ReadOnlySpan<byte> payload) {
        if (connectionId < 0) {
            throw new ArgumentOutOfRangeException(nameof(connectionId));
        }

        byte[] encodedPayload = EncodePayload(payload);
        byte[] encoded = new byte[sizeof(int) + encodedPayload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(encoded, connectionId);
        encodedPayload.CopyTo(encoded.AsSpan(sizeof(int)));
        return encoded;
    }

    public static bool TryReadPeerPayload(
        ReadOnlySpan<byte> source,
        out int connectionId,
        out ReadOnlySpan<byte> payload,
        out int consumed) {
        connectionId = 0;
        payload = default;
        consumed = 0;
        if (source.Length < sizeof(int)
            || !TryReadPayload(source[sizeof(int)..], out payload, out int payloadBytes)) {
            return false;
        }

        connectionId = BinaryPrimitives.ReadInt32LittleEndian(source);
        if (connectionId < 0) {
            return false;
        }
        consumed = sizeof(int) + payloadBytes;
        return true;
    }
}
