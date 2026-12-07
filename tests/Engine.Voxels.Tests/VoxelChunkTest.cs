using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelChunkTest {
        [Theory]
        [InlineData(-17, -2, 15)]
        [InlineData(-16, -1, 0)]
        [InlineData(-1, -1, 15)]
        [InlineData(0, 0, 0)]
        [InlineData(15, 0, 15)]
        [InlineData(16, 1, 0)]
        [InlineData(int.MinValue, -134217728, 0)]
        [InlineData(int.MaxValue, 134217727, 15)]
        public void MapsSignedWorldCellCoordinates(int world, int chunk, int local) {
            Point3 worldCell = new(world, world, world);

            Assert.Equal(new Point3(chunk), VoxelChunk.GetChunkCoordinates(worldCell));
            Assert.Equal(new Point3(local), VoxelChunk.GetLocalCoordinates(worldCell));
        }

        [Fact]
        public void MapsEachAxisIndependently() {
            Point3 worldCell = new(-17, 38, -11);

            Assert.Equal(new Point3(-2, 2, -1), VoxelChunk.GetChunkCoordinates(worldCell));
            Assert.Equal(new Point3(15, 6, 5), VoxelChunk.GetLocalCoordinates(worldCell));
        }

        [Fact]
        public void StoresTheEntireChunkWithYContiguous() {
            VoxelChunk chunk = new(new Point3(-3, 2, 5));
            Assert.Equal(new Point3(-3, 2, 5), chunk.Coordinates);
            Assert.True(chunk.GetDenseCells(out VoxelValue empty).IsEmpty);
            Assert.Equal(default, empty);

            VoxelValue[] copiedCells = new VoxelValue[VoxelChunk.CellCount];
            chunk.CopyCellsTo(copiedCells);
            foreach (VoxelValue value in copiedCells) {
                Assert.Equal(default, value);
            }

            int index = 0;
            for (int z = 0; z < 16; z++) {
                for (int x = 0; x < 16; x++) {
                    for (int y = 0; y < 16; y++) {
                        VoxelValue value = new(index, y, 0x3FFFF);
                        chunk.SetCell(x, y, z, value);
                        index++;
                    }
                }
            }

            ReadOnlySpan<VoxelValue> cells = chunk.GetDenseCells(out _);
            Assert.Equal(VoxelChunk.CellCount, cells.Length);
            chunk.CopyCellsTo(copiedCells);
            index = 0;
            for (int z = 0; z < 16; z++) {
                for (int x = 0; x < 16; x++) {
                    for (int y = 0; y < 16; y++) {
                        VoxelValue value = new(index, y, 0x3FFFF);
                        Assert.Equal(value, chunk.GetCell(x, y, z));
                        Assert.Equal(value, cells[index]);
                        Assert.Equal(value, copiedCells[index]);
                        index++;
                    }
                }
            }
        }

        [Fact]
        public void ExpandsAndRecompactsWithoutLosingPackedBits() {
            VoxelValue uniform = new(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);
            VoxelChunk chunk = new(Point3.Zero, uniform);
            Assert.True(chunk.TryGetUniformValue(out VoxelValue initial));
            Assert.Equal(uniform.Packed, initial.Packed);
            Assert.True(chunk.GetDenseCells(out VoxelValue uniformRead).IsEmpty);
            Assert.Equal(uniform, uniformRead);

            VoxelValue[] copiedCells = new VoxelValue[VoxelChunk.CellCount + 1];
            chunk.CopyCellsTo(copiedCells);
            Assert.All(copiedCells[..VoxelChunk.CellCount], value => Assert.Equal(uniform, value));
            Assert.Equal(default, copiedCells[^1]);
            Assert.Throws<ArgumentOutOfRangeException>("destination",
                () => chunk.CopyCellsTo(copiedCells.AsSpan(0, VoxelChunk.CellCount - 1)));

            chunk.SetCell(23, default);
            Assert.False(chunk.TryCompactUniform(out _));
            Assert.Equal(default, chunk.GetCell(23));
            Assert.Equal(uniform, chunk.GetCell(22));
            Assert.Equal(uniform, chunk.GetCell(VoxelChunk.CellCount - 1));

            chunk.SetCell(23, uniform);
            Assert.True(chunk.TryCompactUniform(out VoxelValue compacted));
            Assert.Equal(uniform.Packed, compacted.Packed);
            Assert.True(chunk.TryGetUniformValue(out _));
            Assert.Equal(uniform, chunk.GetCell(23));
        }

        [Fact]
        public void ReplacesOnlyTheExpectedUniformValue() {
            VoxelValue original = new(0, 3);
            VoxelValue replacement = new(0, 15);
            VoxelChunk chunk = new(Point3.Zero, original);
            Assert.False(chunk.TryReplaceUniform(default, replacement));
            Assert.True(chunk.TryReplaceUniform(original, replacement));
            Assert.Equal(replacement, chunk.GetCell(0));

            chunk.SetCell(23, new VoxelValue(4095, 2, 17));
            Assert.False(chunk.TryReplaceUniform(replacement, default));
            Assert.Equal(new VoxelValue(4095, 2, 17), chunk.GetCell(23));
            Assert.Equal(replacement, chunk.GetCell(24));
        }

        [Fact]
        public void FindsLocalTopmostBlockAndSkipsLitAir() {
            VoxelValue litAir = new(0, VoxelValue.MaximumLight);
            VoxelChunk chunk = new(new Point3(-3, -2, -1), litAir);
            Assert.Equal(-1, chunk.FindTopmostBlock(3, 5));

            chunk.SetCell(3, 0, 5, new VoxelValue(1));
            Assert.Equal(0, chunk.FindTopmostBlock(3, 5));
            chunk.SetCell(3, 7, 5, new VoxelValue(VoxelValue.MaximumBlockId));
            chunk.SetCell(4, 15, 5, new VoxelValue(1));
            Assert.Equal(7, chunk.FindTopmostBlock(3, 5));
            Assert.Equal(-1, chunk.FindTopmostBlock(5, 3));
            Assert.Throws<ArgumentOutOfRangeException>("localX", () => chunk.FindTopmostBlock(-1, 5));
            Assert.Throws<ArgumentOutOfRangeException>("localZ", () => chunk.FindTopmostBlock(3, VoxelChunk.Size));
        }

        [Fact]
        public void CopiesTopmostOffsetsForUniformAndDenseShaftsInZxOrder() {
            VoxelChunk chunk = new(new Point3(-3, -2, -1), new VoxelValue(0, 15, VoxelValue.MaximumData));
            byte[] offsets = new byte[VoxelChunk.Size * VoxelChunk.Size + 1];
            Array.Fill(offsets, byte.MaxValue);
            chunk.CopyTopmostBlockOffsets(offsets);
            Assert.All(offsets[..^1], offset => Assert.Equal((byte)0, offset));
            Assert.Equal(byte.MaxValue, offsets[^1]);

            VoxelValue block = new(VoxelValue.MaximumBlockId, 12, VoxelValue.MaximumData);
            chunk.SetCell(3, 0, 5, block);
            chunk.SetCell(4, 7, 6, block);
            chunk.SetCell(15, 15, 15, block);
            chunk.CopyTopmostBlockOffsets(offsets);
            for (int z = 0; z < VoxelChunk.Size; z++) {
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    Assert.Equal(chunk.FindTopmostBlock(x, z) + 1, offsets[z * VoxelChunk.Size + x]);
                }
            }
            Assert.Equal((byte)1, offsets[5 * VoxelChunk.Size + 3]);
            Assert.Equal((byte)8, offsets[6 * VoxelChunk.Size + 4]);
            Assert.Equal((byte)VoxelChunk.Size, offsets[^2]);
            Assert.Equal(byte.MaxValue, offsets[^1]);

            VoxelChunk solid = new(Point3.Zero, block);
            solid.CopyTopmostBlockOffsets(offsets);
            Assert.All(offsets[..^1], offset => Assert.Equal((byte)VoxelChunk.Size, offset));
            Assert.Throws<ArgumentOutOfRangeException>("destination", () => chunk.CopyTopmostBlockOffsets(offsets.AsSpan(2)));
        }

        [Fact]
        public void UniformSnapshotStaysIndependentWhenEitherChunkChanges() {
            VoxelValue original = new(VoxelValue.MaximumBlockId, 15, VoxelValue.MaximumData);
            VoxelChunk chunk = new(new Point3(-3, -2, -1), original);
            VoxelChunk snapshot = chunk.CreateSnapshot();

            VoxelValue replacement = new(24, 2, 1);
            Assert.True(chunk.TryReplaceUniform(original, replacement));
            Assert.True(snapshot.TryGetUniformValue(out VoxelValue snapshotValue));
            Assert.Equal(original, snapshotValue);
            snapshot.SetCell(0, new VoxelValue(7));

            Assert.Equal(chunk.Coordinates, snapshot.Coordinates);
            Assert.Equal(replacement, chunk.GetCell(0));
            Assert.Equal(replacement, chunk.GetCell(1));
            Assert.Equal(new VoxelValue(7), snapshot.GetCell(0));
            Assert.Equal(original, snapshot.GetCell(1));
        }

        [Theory]
        [InlineData(-1, 0, 0, "localX")]
        [InlineData(16, 0, 0, "localX")]
        [InlineData(0, -1, 0, "localY")]
        [InlineData(0, 16, 0, "localY")]
        [InlineData(0, 0, -1, "localZ")]
        [InlineData(0, 0, 16, "localZ")]
        public void RejectsOutOfRangeLocalCoordinates(int x, int y, int z, string parameter) {
            VoxelChunk chunk = new(default);

            Assert.Throws<ArgumentOutOfRangeException>(parameter, () => chunk.GetCell(x, y, z));
            Assert.Throws<ArgumentOutOfRangeException>(parameter, () => chunk.SetCell(x, y, z, new VoxelValue(1)));
        }

        [Fact]
        public void ChecksInclusiveHeightAndPartialBoundaryChunks() {
            VoxelWorldHeight height = new(-17, 16);

            Assert.Equal(-17, height.MinY);
            Assert.Equal(16, height.MaxY);
            Assert.True(height.ContainsCell(-17));
            Assert.True(height.ContainsCell(16));
            Assert.False(height.ContainsCell(-18));
            Assert.False(height.ContainsCell(17));
            Assert.True(height.IntersectsChunk(-2));
            Assert.True(height.IntersectsChunk(1));
            Assert.False(height.IntersectsChunk(-3));
            Assert.False(height.IntersectsChunk(2));
        }

        [Fact]
        public void SupportsASingleCellHeightAndFullIntegerRange() {
            VoxelWorldHeight oneLevel = new(-1, -1);
            Assert.True(oneLevel.ContainsCell(-1));
            Assert.True(oneLevel.IntersectsChunk(-1));
            Assert.False(oneLevel.IntersectsChunk(0));

            VoxelWorldHeight fullRange = new(int.MinValue, int.MaxValue);
            Assert.True(fullRange.ContainsCell(int.MinValue));
            Assert.True(fullRange.ContainsCell(int.MaxValue));
            Assert.True(fullRange.IntersectsChunk(-134217728));
            Assert.True(fullRange.IntersectsChunk(134217727));
        }

        [Fact]
        public void RejectsReversedHeightBounds() {
            Assert.Throws<ArgumentOutOfRangeException>("maxY", () => new VoxelWorldHeight(16, -17));
        }
    }
}
