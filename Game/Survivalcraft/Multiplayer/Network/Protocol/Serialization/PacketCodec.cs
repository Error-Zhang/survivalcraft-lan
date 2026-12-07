using Engine;
using Survivalcraft.Transport;

namespace Game.Network;

internal static class PacketCodec {
    const byte PacketMarker = 0x88;
    const int MaximumPooledBuffers = 4;
    const int MaximumPooledBufferCapacity = 512 * 1024;
    static readonly Lock s_poolLock = new();
    static readonly Stack<MemoryStream> s_packetBuffers = new(MaximumPooledBuffers);

    public static byte[] Encode(Packet packet) {
        MemoryStream buffer = RentBuffer();
        try {
            using PacketStreamWriter writer = new(buffer);
            writer.Write(PacketMarker);
            writer.Write(packet.ID);
            packet.Serialize(new PacketSerializer(writer));
            return writer.Data();
        }
        finally {
            ReturnBuffer(buffer);
        }
    }

    public static List<Packet> Decode(byte[] payload, Func<Packet>[] factories) {
        List<Packet> packets = [];
        if (payload == null || payload.Length == 0) {
            return packets;
        }

        MemoryStream buffer = RentBuffer();
        byte packetId = 0;
        try {
            PacketPayloadCompression.Decompress(payload, buffer);
            buffer.Position = 0;
            using PacketStreamReader reader = new(buffer);
            PacketSerializer archive = new(reader);
            while (buffer.Position < buffer.Length) {
                if (reader.ReadByte() != PacketMarker) {
                    Log.Information("联机数据包标记无效。");
                    break;
                }

                packetId = reader.ReadByte();
                Func<Packet> factory = Volatile.Read(ref factories[packetId]);
                if (factory == null) {
                    Log.Information($"未注册的联机数据包编号 {packetId}。");
                    break;
                }
                Packet packet = factory();
                packet.Serialize(archive);
                packets.Add(packet);
            }
        }
        catch (Exception exception) {
            packets.Clear();
            Log.Information($"读取联机数据包 {packetId} 失败。{exception.Message}");
        }
        finally {
            ReturnBuffer(buffer);
        }
        return packets;
    }

    static MemoryStream RentBuffer() {
        lock (s_poolLock) {
            if (s_packetBuffers.TryPop(out MemoryStream buffer)) {
                return buffer;
            }
        }
        return new MemoryStream();
    }

    static void ReturnBuffer(MemoryStream buffer) {
        // 读写器结束后归还，整批结果只持有独立数据。超大缓冲区仅供当次使用。
        if (buffer.Capacity <= MaximumPooledBufferCapacity) {
            buffer.SetLength(0);
            lock (s_poolLock) {
                if (s_packetBuffers.Count < MaximumPooledBuffers) {
                    s_packetBuffers.Push(buffer);
                    return;
                }
            }
        }
        buffer.Dispose();
    }
}
