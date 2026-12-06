using Engine.Graphics;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CompressedTexture2DTest {
    [Fact]
    public void ParametersReadBoth24BitDimensionsAndRestoreTheStreamPosition() {
        using MemoryStream stream = new([8, 9, 10, ..Header(0x012345, 0x065432, 12, 10)]);
        stream.Position = 3;

        Assert.True(CompressedTexture2D.GetParameters(stream, out int width, out int height, out int blockWidth, out int blockHeight));
        Assert.Equal((0x012345, 0x065432, 12, 10), (width, height, blockWidth, blockHeight));
        Assert.Equal(3, stream.Position);
    }

    [Fact]
    public void ParametersReadAFragmentedForwardOnlyHeader() {
        using ShortReadStream stream = new([..Header(17, 33, 8, 6), 0x42]);

        Assert.True(CompressedTexture2D.GetParameters(stream, out int width, out int height, out int blockWidth, out int blockHeight));
        Assert.Equal((17, 33, 8, 6), (width, height, blockWidth, blockHeight));
        Assert.Equal(0x42, stream.ReadByte());
    }

    [Theory]
    [InlineData(4, 7)]
    [InlineData(6, 4)]
    [InlineData(7, 0)]
    [InlineData(13, 2)]
    public void ParametersRejectUnsupportedFootprintsDimensionsAndVolumeHeaders(int offset, byte value) {
        byte[] header = Header(1, 1, 4, 4);
        header[offset] = value;
        using MemoryStream stream = new(header);

        Assert.False(CompressedTexture2D.GetParameters(stream, out int width, out int height, out int blockWidth, out int blockHeight));
        Assert.Equal((0, 0, 0, 0), (width, height, blockWidth, blockHeight));
        Assert.Equal(0, stream.Position);
    }

    [Fact]
    public void ParametersRejectATruncatedHeaderAndLoadRejectsATruncatedPayload() {
        byte[] header = Header(5, 5, 4, 4);
        using MemoryStream truncatedHeader = new(header[..15]);
        using MemoryStream truncatedPayload = new([..header, ..new byte[63]]);

        Assert.False(CompressedTexture2D.GetParameters(truncatedHeader, out _, out _, out _, out _));
        Assert.Throws<EndOfStreamException>(() => CompressedTexture2D.Load(truncatedPayload));
    }

    static byte[] Header(int width, int height, byte blockWidth, byte blockHeight) => [
        0x13, 0xab, 0xa1, 0x5c, blockWidth, blockHeight, 1,
        (byte)width, (byte)(width >> 8), (byte)(width >> 16),
        (byte)height, (byte)(height >> 8), (byte)(height >> 16), 1, 0, 0
    ];

    sealed class ShortReadStream(byte[] bytes) : MemoryStream(bytes) {
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(2, buffer.Length)]);
    }
}
