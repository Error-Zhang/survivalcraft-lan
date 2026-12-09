using System.Text;

namespace Survivalcraft.Transport;

/// <summary>
/// 联机数据流读写器。该层只负责压缩载荷和字节流生命周期，不依赖游戏包类型。
/// </summary>
public sealed class PacketStreamReader : BinaryReader {
    public PacketStreamReader(byte[] compressedData) : base(PacketPayloadCompression.DecompressToStream(compressedData)) { }

    public PacketStreamReader(MemoryStream buffer) : base(buffer, Encoding.UTF8, leaveOpen: true) { }
}

public sealed class PacketStreamWriter : BinaryWriter {
    static readonly Stream s_closedStream = CreateClosedStream();
    readonly bool m_borrowedBuffer;

    public PacketStreamWriter() : base(new MemoryStream()) { }

    public PacketStreamWriter(MemoryStream buffer) : base(buffer, Encoding.UTF8, leaveOpen: true) {
        m_borrowedBuffer = true;
    }

    protected override void Dispose(bool disposing) {
        if (disposing && m_borrowedBuffer) {
            OutStream = s_closedStream;
            return;
        }
        base.Dispose(disposing);
    }

    static Stream CreateClosedStream() {
        MemoryStream stream = new();
        stream.Dispose();
        return stream;
    }

    public byte[] Data() {
        Flush();
        BaseStream.Seek(0, SeekOrigin.Begin);
        return PacketPayloadCompression.Compress(BaseStream);
    }
}
