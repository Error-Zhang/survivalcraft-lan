using System.Buffers.Binary;

namespace Survivalcraft.Transport;

public enum RelayMessageType : byte {
    CreateRoom = 1,
    RoomCreated = 2,
    JoinRoom = 3,
    JoinAccepted = 4,
    JoinRejected = 5,
    PeerJoined = 6,
    PeerLeft = 7,
    DataToHost = 8,
    DataToPeer = 9,
    CloseRoom = 10
}

public static class RelayFrameCodec {
    public const uint Magic = 0x5343524C;
    public const byte Version = 1;
    public const string ConnectionKey = "x26.08.01";
    public const int MaxPayloadLength = 64 * 1024;
    public const byte ChannelsCount = 2;
    public const int HeaderSize = sizeof(uint) + sizeof(byte) + sizeof(byte);

    public static bool TryWriteHeader(Span<byte> destination, RelayMessageType type) {
        if (destination.Length < HeaderSize) {
            return false;
        }

        // 帧头按小端顺序保存标识、版本和消息类型。
        BinaryPrimitives.WriteUInt32LittleEndian(destination, Magic);
        destination[sizeof(uint)] = Version;
        destination[sizeof(uint) + sizeof(byte)] = (byte)type;
        return true;
    }

    public static bool TryReadFrame(ReadOnlySpan<byte> frame, out RelayMessageType type, out ReadOnlySpan<byte> body) {
        type = default;
        body = default;
        if (frame.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(frame) != Magic
            || frame[sizeof(uint)] != Version) {
            return false;
        }

        type = (RelayMessageType)frame[sizeof(uint) + sizeof(byte)];
        body = frame[HeaderSize..];
        return true;
    }
}
