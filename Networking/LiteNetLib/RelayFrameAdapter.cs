using LiteNetLib.Utils;

namespace Survivalcraft.Transport.LiteNetLib;

public static class RelayFrameAdapter {
    public static NetDataWriter Begin(RelayMessageType type) {
        Span<byte> header = stackalloc byte[RelayFrameCodec.HeaderSize];
        RelayFrameCodec.TryWriteHeader(header, type);
        NetDataWriter writer = new();
        writer.Put(header);
        return writer;
    }

    public static bool TryReadHeader(NetDataReader? reader, out RelayMessageType type) {
        type = default;
        if (reader == null || !RelayFrameCodec.TryReadFrame(reader.GetRemainingBytesSpan(), out type, out _)) {
            return false;
        }

        reader.SkipBytes(RelayFrameCodec.HeaderSize);
        return true;
    }
}
