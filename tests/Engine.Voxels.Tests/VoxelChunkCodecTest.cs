using Engine;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelChunkCodecTest {
        static readonly Point3 s_coordinates = new(-2, 3, -6);

        [Fact]
        public void EncodesUniformMaximumCellInSixBytes() {
            VoxelValue value = new(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);
            VoxelChunk source = new(s_coordinates, value);
            Span<byte> buffer = stackalloc byte[6];

            int length = VoxelChunkCodec.Write(buffer, source);

            Assert.Equal(6, length);
            Assert.Equal(length, VoxelChunkCodec.Read(buffer, s_coordinates, out VoxelChunk decoded));
            Assert.Equal(s_coordinates, decoded.Coordinates);
            Assert.True(decoded.TryGetUniformValue(out VoxelValue decodedValue));
            Assert.Equal(new VoxelValue(VoxelValue.MaximumBlockId, 0, VoxelValue.MaximumData), decodedValue);
        }

        [Fact]
        public void EncodesUniformLitAirInOneByte() {
            VoxelChunk source = new(s_coordinates, new VoxelValue(0, VoxelValue.MaximumLight));
            Span<byte> buffer = stackalloc byte[1];

            Assert.Equal(1, VoxelChunkCodec.Write(buffer, source));
            Assert.Equal(1, VoxelChunkCodec.Read(buffer, s_coordinates, out VoxelChunk decoded));
            Assert.Null(decoded);
        }

        [Theory]
        [InlineData(0, 0, 1)]
        [InlineData(0, 1, 6)]
        [InlineData(4095, 262143, 6)]
        public void EncodesDenseCellsWithOnlyLightDifferencesAsUniform(int block, int data, int encodedLength) {
            VoxelValue value = new(block, 0, data);
            VoxelChunk source = new(s_coordinates, value);
            source.SetCell(2048, new VoxelValue(block, 15, data));
            Assert.False(source.TryGetUniformValue(out _));
            byte[] buffer = new byte[encodedLength];

            Assert.Equal(encodedLength, VoxelChunkCodec.Write(buffer, source));
            Assert.Equal(encodedLength, VoxelChunkCodec.Read(buffer, s_coordinates, out VoxelChunk decoded));
            if (encodedLength == 1) {
                Assert.Null(decoded);
            }
            else {
                Assert.True(decoded.TryGetUniformValue(out VoxelValue decodedValue));
                Assert.Equal(value, decodedValue);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(4095)]
        public void DecodesRepeatedIdenticalRunsWithoutDenseStorage(int block) {
            byte[] buffer = new byte[VoxelChunkCodec.MaximumEncodedSize];
            buffer[0] = 2;
            int bytes = 1;
            VoxelValue value = new(block);
            for (int remaining = VoxelChunk.CellCount; remaining > 0;) {
                int count = Math.Min(remaining, VoxelRunCodec.MaximumRunLength);
                bytes += VoxelRunCodec.Write(buffer.AsSpan(bytes), value, count);
                remaining -= count;
            }

            Assert.Equal(bytes, VoxelChunkCodec.Read(buffer.AsSpan(0, bytes), s_coordinates, out VoxelChunk decoded));
            if (block == 0) {
                Assert.Null(decoded);
            }
            else {
                Assert.True(decoded.TryGetUniformValue(out VoxelValue decodedValue));
                Assert.Equal(value, decodedValue);
            }
        }

        [Fact]
        public void NetworkEncodingPreservesLightInBothRegularAndExtendedRuns() {
            VoxelChunk chunk = new(s_coordinates, new VoxelValue(0, 14));
            VoxelValue varied = new(4095, 7, 262143);
            chunk.SetCell(58, varied);
            byte[] buffer = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];

            int size = VoxelChunkCodec.Write(buffer, chunk, includeLight: true);

            Assert.Equal(size, VoxelChunkCodec.Read(buffer.AsSpan(0, size), s_coordinates, out VoxelChunk decoded, includeLight: true));
            Assert.Equal(new VoxelValue(0, 14), decoded.GetCell(0));
            Assert.Equal(varied, decoded.GetCell(58));
            Assert.Equal(new VoxelValue(0, 14), decoded.GetCell(VoxelChunk.CellCount - 1));

            Assert.Throws<InvalidDataException>(() =>
                VoxelChunkCodec.Read(buffer.AsSpan(0, size - 1), s_coordinates, out _, includeLight: true));
            buffer[size - 1] = 16;
            Assert.Throws<InvalidDataException>(() =>
                VoxelChunkCodec.Read(buffer.AsSpan(0, size), s_coordinates, out _, includeLight: true));
        }

        [Fact]
        public void RoundTripsSparseCellsAndRejectsTruncatedRuns() {
            VoxelChunk source = new(s_coordinates);
            source.SetCell(3, new VoxelValue(1025, 6, 75));
            source.SetCell(VoxelChunk.CellCount - 1, new VoxelValue(VoxelValue.MaximumBlockId, 14, VoxelValue.MaximumData));
            byte[] buffer = new byte[VoxelChunkCodec.MaximumEncodedSize];

            int length = VoxelChunkCodec.Write(buffer, source);
            int decodedLength = VoxelChunkCodec.Read(buffer.AsSpan(0, length), s_coordinates, out VoxelChunk decoded);

            Assert.Equal(length, decodedLength);
            Assert.Equal(s_coordinates, decoded.Coordinates);
            Assert.Equal(default, decoded.GetCell(0));
            Assert.Equal(new VoxelValue(1025, 0, 75), decoded.GetCell(3));
            Assert.Equal(default, decoded.GetCell(VoxelChunk.CellCount - 2));
            Assert.Equal(new VoxelValue(VoxelValue.MaximumBlockId, 0, VoxelValue.MaximumData), decoded.GetCell(VoxelChunk.CellCount - 1));
            Assert.Throws<InvalidDataException>(() =>
                VoxelChunkCodec.Read(buffer.AsSpan(0, length - 1), s_coordinates, out _));
        }
    }
}
