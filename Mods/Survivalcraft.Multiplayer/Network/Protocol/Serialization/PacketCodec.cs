using Engine;

namespace Game.Network;

internal static class PacketCodec {
    const byte PacketMarker = 0x88;

    public static byte[] Encode(Packet packet) {
        using PacketStreamWriter writer = new();
        writer.Write(PacketMarker);
        writer.Write(packet.ID);
        packet.Serialize(new PacketSerializer(writer));
        return writer.Data();
    }

    public static List<Packet> Decode(byte[] payload, Func<Packet>[] factories) {
        List<Packet> packets = [];
        if (payload == null || payload.Length == 0) {
            return packets;
        }

        byte packetId = 0;
        try {
            using PacketStreamReader reader = new(payload);
            PacketSerializer archive = new(reader);
            while (reader.BaseStream.Position < reader.BaseStream.Length) {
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
        return packets;
    }
}
