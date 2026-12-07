using Game.Network;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PacketBufferReuseTest {
    const byte PacketMarker = 0x88;

    [Fact]
    public void ReusedBufferWritesTheSameBytesAndDoesNotChangeEarlierResults() {
        ProbePacket large = new() { Data = Enumerable.Range(0, 20_000).Select(i => (byte)(i % 251)).ToArray() };
        using PacketStreamWriter legacy = new();
        WritePacket(legacy, large);

        byte[] first = PacketCodec.Encode(large);
        Assert.Equal(legacy.Data(), first);

        ProbePacket small = new() { Data = [10, 20, 30] };
        using PacketStreamWriter legacySmall = new();
        WritePacket(legacySmall, small);
        byte[] second = PacketCodec.Encode(small);
        Assert.Equal(legacySmall.Data(), second);
        Assert.Equal(legacy.Data(), first);

        Func<Packet>[] factories = CreateFactories();
        ProbePacket readLarge = Assert.IsType<ProbePacket>(Assert.Single(PacketCodec.Decode(first, factories)));
        ProbePacket readSmall = Assert.IsType<ProbePacket>(Assert.Single(PacketCodec.Decode(second, factories)));
        Assert.Equal(large.Data, readLarge.Data);
        Assert.Equal(small.Data, readSmall.Data);
    }

    [Fact]
    public void CompletePacketBatchKeepsItsOrderAndFailedParsingDiscardsTheBatch() {
        ProbePacket first = new() { Data = [1, 2] };
        ProbePacket second = new() { Data = [3] };
        using PacketStreamWriter writer = new();
        WritePacket(writer, first);
        WritePacket(writer, second);
        byte[] batch = writer.Data();
        Func<Packet>[] factories = CreateFactories();

        Assert.Collection(PacketCodec.Decode(batch, factories),
            packet => Assert.Equal(first.Data, Assert.IsType<ProbePacket>(packet).Data),
            packet => Assert.Equal(second.Data, Assert.IsType<ProbePacket>(packet).Data));

        int calls = 0;
        factories[ProbePacket.PacketId] = () => ++calls == 2 ? throw new InvalidOperationException("测试包实例化失败。") : new ProbePacket();
        Assert.Empty(PacketCodec.Decode(batch, factories));
        Assert.Equal(2, PacketCodec.Decode(batch, CreateFactories()).Count);
    }

    [Fact]
    public void RetainedSerializerCannotAccessABufferAfterItsLeaseEnds() {
        ProbePacket sent = new() { Data = [1] };
        byte[] encoded = PacketCodec.Encode(sent);
        ProbePacket received = Assert.IsType<ProbePacket>(Assert.Single(PacketCodec.Decode(encoded, CreateFactories())));

        Assert.Throws<ObjectDisposedException>(() => sent.Serializer.Raw(new byte[1].AsSpan()));
        Assert.Throws<ObjectDisposedException>(() => received.Serializer.Raw(new byte[1].AsSpan()));
    }

    [Fact]
    public void ConcurrentPacketsKeepTheirDataAndCanEncodeDuringSerialization() {
        Func<Packet>[] factories = CreateFactories();
        Parallel.For(0, 32, index => {
            byte[] expected = new byte[100 + index];
            Array.Fill(expected, (byte)index);
            ProbePacket packet = new() { Data = expected };
            packet.WhileWriting = () => {
                ProbePacket nested = new() { Data = [42] };
                byte[] encoded = PacketCodec.Encode(nested);
                Assert.Equal(nested.Data, Assert.IsType<ProbePacket>(Assert.Single(PacketCodec.Decode(encoded, factories))).Data);
            };
            byte[] bytes = PacketCodec.Encode(packet);
            Assert.Equal(expected, Assert.IsType<ProbePacket>(Assert.Single(PacketCodec.Decode(bytes, factories))).Data);
        });
    }

    static Func<Packet>[] CreateFactories() {
        Func<Packet>[] factories = new Func<Packet>[256];
        factories[ProbePacket.PacketId] = static () => new ProbePacket();
        return factories;
    }

    static void WritePacket(PacketStreamWriter writer, ProbePacket packet) {
        writer.Write(PacketMarker);
        writer.Write(packet.ID);
        packet.Serialize(new PacketSerializer(writer));
    }

    sealed class ProbePacket : Packet {
        public const byte PacketId = 99;
        public override byte ID => PacketId;
        public byte[] Data;
        public PacketSerializer Serializer;
        public Action WhileWriting;

        public override void Serialize(PacketSerializer serializer) {
            Serializer = serializer;
            if (serializer.IsWriting) {
                WhileWriting?.Invoke();
            }
            serializer.Buffer(ref Data, 1_000_000);
        }

        public override void Handle(bool isServer) { }
    }
}
