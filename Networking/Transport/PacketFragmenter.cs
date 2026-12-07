using System.Buffers.Binary;

namespace Survivalcraft.Transport;

public static class PacketFragmenter {
    private const uint Magic = 0x4E46434B;
    private const byte Version = 2;
    private const int LengthSize = sizeof(ushort);
    private const int FragmentHeaderSize = sizeof(uint) + sizeof(byte) + 3 * sizeof(int) + 2 * LengthSize;
    private const int MinFragmentSize = 256;
    private const int MaxFragmentSize = 60 * 1024;
    // 单个游戏数据包允许达到 64 MiB，压缩流还需要协议头和不可压缩数据的余量。
    public const int MaximumMessageLength = 128 * 1024 * 1024;

    private static int s_messageId = 1;

    public static IEnumerable<byte[]> Fragment(ReadOnlyMemory<byte> payload, int configuredFragmentSize) {
        if (payload.Length > MaximumMessageLength) {
            throw new ArgumentOutOfRangeException(nameof(payload), $"载荷不能超过 {MaximumMessageLength} 字节。");
        }

        int fragmentSize = ClampSize(configuredFragmentSize);
        if (payload.Length <= fragmentSize) {
            yield return EncodeDirect(payload.Span);
            yield break;
        }

        int messageId = Interlocked.Increment(ref s_messageId);
        for (int offset = 0; offset < payload.Length;) {
            int length = Math.Min(fragmentSize, payload.Length - offset);
            yield return EncodeFragment(payload.Span.Slice(offset, length), messageId, payload.Length, offset);
            offset += length;
        }
    }

    internal static int ClampSize(int configuredSize) => Math.Clamp(configuredSize, MinFragmentSize, MaxFragmentSize);

    internal static bool TryReadFrame(
        ReadOnlySpan<byte> frame,
        out FragmentHeader? header,
        out ReadOnlySpan<byte> body
    ) {
        header = null;
        body = default;
        if (frame.Length < LengthSize) {
            return false;
        }

        if (frame.Length < sizeof(uint) || BinaryPrimitives.ReadUInt32LittleEndian(frame) != Magic) {
            int directLength = BinaryPrimitives.ReadUInt16LittleEndian(frame);
            if (directLength > frame.Length - LengthSize) {
                return false;
            }

            body = frame.Slice(LengthSize, directLength);
            return true;
        }

        if (frame.Length < FragmentHeaderSize || frame[4] != Version) {
            return false;
        }

        int messageId = BinaryPrimitives.ReadInt32LittleEndian(frame[5..]);
        int totalLength = BinaryPrimitives.ReadInt32LittleEndian(frame[9..]);
        int offset = BinaryPrimitives.ReadInt32LittleEndian(frame[13..]);
        int length = BinaryPrimitives.ReadUInt16LittleEndian(frame[17..]);
        int bodyLength = BinaryPrimitives.ReadUInt16LittleEndian(frame[19..]);
        if (length == 0 || length != bodyLength || length > frame.Length - FragmentHeaderSize
            || offset < 0 || totalLength < length || totalLength > MaximumMessageLength
            || offset > totalLength - length) {
            return false;
        }

        header = new FragmentHeader(messageId, totalLength, offset);
        body = frame.Slice(FragmentHeaderSize, length);
        return true;
    }

    private static byte[] EncodeDirect(ReadOnlySpan<byte> payload) {
        byte[] frame = new byte[LengthSize + payload.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)payload.Length);
        payload.CopyTo(frame.AsSpan(LengthSize));
        return frame;
    }

    private static byte[] EncodeFragment(ReadOnlySpan<byte> body, int messageId, int totalLength, int offset) {
        byte[] frame = new byte[FragmentHeaderSize + body.Length];
        Span<byte> header = frame;
        BinaryPrimitives.WriteUInt32LittleEndian(header, Magic);
        header[4] = Version;
        BinaryPrimitives.WriteInt32LittleEndian(header[5..], messageId);
        BinaryPrimitives.WriteInt32LittleEndian(header[9..], totalLength);
        BinaryPrimitives.WriteInt32LittleEndian(header[13..], offset);
        // 分片长度字段和 LiteNetLib 原字节数组前缀分别占两个字节。
        BinaryPrimitives.WriteUInt16LittleEndian(header[17..], (ushort)body.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(header[19..], (ushort)body.Length);
        body.CopyTo(header[FragmentHeaderSize..]);
        return frame;
    }

    internal readonly record struct FragmentHeader(int MessageId, int TotalLength, int Offset);
}
