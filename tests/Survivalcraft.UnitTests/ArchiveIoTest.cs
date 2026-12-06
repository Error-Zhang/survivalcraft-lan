using System.Runtime.InteropServices;
using System.Xml.Linq;
using Engine.Serialization;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ArchiveIoTest {
    [Fact]
    public void ResetClosesTheOldOwnedStreamAndLeavesTheNewBorrowedStreamOpen() {
        using MemoryStream first = new();
        using MemoryStream second = new();
        using (BinaryOutputArchive output = new(first)) {
            output.Serialize("first", 12345);
            output.Reset(first, version: 1);
            Assert.True(first.CanWrite);
            output.Reset(second, leaveOpen: true, version: 2);
            Assert.False(first.CanWrite);
            output.Serialize("value", 54321);
            Assert.Equal(2, output.Version);
        }
        Assert.True(second.CanWrite);
        second.Position = 0;
        using MemoryStream inputOwned = new([0]);
        using (BinaryInputArchive input = new(inputOwned)) {
            input.Reset(second, leaveOpen: true);
            Assert.False(inputOwned.CanRead);
            int value = 0;
            input.Serialize("value", ref value);
            Assert.Equal(54321, value);
        }
        Assert.True(second.CanRead);
    }

    [Fact]
    public void BinaryArchiveAcceptsShortReadsAndRetainsTheTargetOnTruncation() {
        using ShortReadStream stream = new([3, 4, 5, 6, 7, 8]);
        using BinaryInputArchive input = new(stream);
        byte[] bytes = [];
        input.Serialize(null, ref bytes);
        Assert.Equal(new byte[] { 4, 5, 6 }, bytes);

        byte[] previous = bytes;
        Assert.Throws<EndOfStreamException>(() => input.Serialize(null, 3, ref bytes));
        Assert.Same(previous, bytes);
    }

    [Fact]
    public void NegativeBinaryCountsAreRejectedBeforeLoadingItems() {
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write7BitEncodedInt(-1);
        writer.Write7BitEncodedInt(-1);
        stream.Position = 0;
        using BinaryInputArchive input = new(stream);
        byte[] bytes = [7];
        Assert.Throws<InvalidDataException>(() => input.Serialize(null, ref bytes));
        Assert.Equal(new byte[] { 7 }, bytes);
        Assert.Throws<InvalidDataException>(() => input.SerializeCollection<int>(null));
    }

    [Fact]
    public void StructuresUseTheSameBytesAndRejectPartialData() {
        using MemoryStream stream = new();
        using EngineBinaryWriter writer = new(stream, leaveOpen: true);
        writer.WriteStruct(new Header(0x1234, 0x5678));
        Assert.Equal(new byte[] { 0x34, 0x12, 0x78, 0x56 }, stream.ToArray());
        stream.Position = 0;
        using EngineBinaryReader reader = new(stream, leaveOpen: true);
        Assert.Equal(new Header(0x1234, 0x5678), reader.ReadStruct<Header>());
        stream.Position = 1;
        Assert.Throws<EndOfStreamException>(() => reader.ReadStruct<Header>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ObjectReferencesKeepIdentityAndAllowACycle(bool xml) {
        using MemoryStream stream = new();
        XElement root = new("root");
        using OutputArchive output = xml ? new XmlOutputArchive(root) : new BinaryOutputArchive(stream, leaveOpen: true);
        GraphNode shared = new() { Value = 7 };
        shared.Next = shared;
        output.Serialize("first", shared);
        output.Serialize("second", shared);
        output.Serialize("equal", new GraphNode { Value = 7 });
        output.Serialize<GraphNode>("empty", null);
        stream.Position = 0;

        using InputArchive input = xml ? new XmlInputArchive(root) : new BinaryInputArchive(stream, leaveOpen: true);
        GraphNode first = input.Serialize<GraphNode>("first");
        Assert.Equal(7, first.Value);
        Assert.Same(first, first.Next);
        Assert.Same(first, input.Serialize<GraphNode>("second"));
        Assert.NotSame(first, input.Serialize<GraphNode>("equal"));
        GraphNode overwritten = first;
        input.Serialize("empty", ref overwritten);
        Assert.Null(overwritten);
    }

    [Fact]
    public void XmlDictionaryReadsScalarAndStructuredKeysAndUpdatesExistingValues() {
        XElement root = new("root");
        XmlOutputArchive output = new(root);
        output.SerializeDictionary("scalar", new Dictionary<int, int> { [15] = 19 });
        output.SerializeDictionary("structured", new Dictionary<ComplexKey, int> { [new(2)] = 27, [new(3)] = 39 });

        XmlInputArchive input = new(root);
        Dictionary<int, int> scalar = new() { [15] = 0 };
        input.SerializeDictionary("scalar", scalar);
        Assert.Equal(19, scalar[15]);
        Dictionary<ComplexKey, int> structured = new() { [new(2)] = 0 };
        input.SerializeDictionary("structured", structured);
        Assert.Equal(27, structured[new(2)]);
        Assert.Equal(39, structured[new(3)]);
        Assert.Same(root, input.Node);
    }

    [Fact]
    public void XmlRestoresCursorAndObjectStackWhenSerializerThrows() {
        XElement root = new("root", new XAttribute("other", 41));
        XmlOutputArchive output = new(root);
        output.Serialize("failure", new FailingObject());
        Assert.Throws<InvalidOperationException>(() => output.Serialize("failedWrite", new FailingObject { ThrowOnWrite = true }));
        Assert.Same(root, output.Node);
        output.Serialize("after", 42);
        Assert.Equal(42, (int?)root.Attribute("after"));

        XmlInputArchive input = new(root);
        Assert.Throws<InvalidOperationException>(() => input.Serialize<FailingObject>("failure"));
        Assert.Same(root, input.Node);
        Assert.Empty(input.Stack);
        int other = 0;
        input.Serialize("other", ref other);
        Assert.Equal(41, other);
    }

    sealed class ShortReadStream(byte[] data) : MemoryStream(data) {
        public override bool CanSeek => false;
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    readonly record struct Header(ushort Kind, ushort Size);

    public sealed class GraphNode : ISerializable {
        public int Value;
        public GraphNode Next;

        public void Serialize(OutputArchive archive) {
            archive.Serialize("value", Value);
            archive.Serialize("next", Next);
        }

        public void Serialize(InputArchive archive) {
            archive.Serialize("value", ref Value);
            archive.Serialize("next", ref Next);
        }

        public override bool Equals(object other) => other is GraphNode node && node.Value == Value;
        public override int GetHashCode() => Value;
    }

    public record struct ComplexKey(int Value) : ISerializable {
        public void Serialize(OutputArchive archive) => archive.Serialize("value", Value);
        public void Serialize(InputArchive archive) {
            int value = 0;
            archive.Serialize("value", ref value);
            Value = value;
        }
    }

    public sealed class FailingObject : ISerializable {
        public bool ThrowOnWrite { get; init; }

        public void Serialize(OutputArchive archive) {
            if (ThrowOnWrite) {
                throw new InvalidOperationException("写入失败");
            }
        }

        public void Serialize(InputArchive archive) => throw new InvalidOperationException("读取失败");
    }
}
