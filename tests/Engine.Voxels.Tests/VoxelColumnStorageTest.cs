using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelColumnStorageTest {
    [Fact]
    public void TopmostQueryIncludesItsCeilingAndHandlesNegativeSections() {
        VoxelChunkColumn column = new(new Point2(-1, 2), -2, 3);
        VoxelChunk lower = new(new Point3(-1, -2, 2), new VoxelValue(7));
        VoxelChunk upper = new(new Point3(-1, 0, 2));
        upper.SetCell(4, 15, 3, new VoxelValue(8));
        upper.SetCell(4, 1, 3, new VoxelValue(9));
        column.SetChunk(-2, lower);
        column.SetChunk(0, upper);

        Assert.True(column.TryGetTopmostBlock(4, 3, 1, out int top));
        Assert.Equal(1, top);
        Assert.True(column.TryGetTopmostBlock(4, 3, -18, out top));
        Assert.Equal(-18, top);
        Assert.False(column.TryGetTopmostBlock(4, 3, -33, out _));
    }
        [Fact]
        public void IndexKeepsSurvivingColumnsAcrossRemovalRebuildAndSlotReuse() {
            VoxelColumnIndex<object> index = new();
            Point2 origin = new(-17, 31);
            object retained = new();
            Assert.True(index.TryAdd(origin, retained));
            Assert.False(index.TryAdd(origin, new object()));
            Assert.False(index.TryRemove(origin, new object()));

            Dictionary<Point2, object> active = new() { [origin] = retained };
            for (int step = 0; step < 8; step++) {
                for (int i = 0; i < 300; i++) {
                    Point2 coordinates = new(i - 150, step * 61 - 210);
                    object column = new();
                    Assert.True(index.TryAdd(coordinates, column));
                    active.Add(coordinates, column);
                }
                foreach ((Point2 coordinates, object column) in active) {
                    Assert.Same(column, index.Find(coordinates));
                    if (coordinates != origin && (coordinates.X & 3) != 0) {
                        Assert.True(index.TryRemove(coordinates, column));
                        active.Remove(coordinates);
                        Assert.Null(index.Find(coordinates));
                    }
                }
            }
        }

        [Fact]
        public void TopmostBlockSkipsLitAirAndUsesSignedWorldHeight() {
            Point2 coordinates = new(10, -10);
            VoxelChunkColumn column = new(coordinates, -2, 4);
            column.SetChunk(0, new VoxelChunk(new Point3(10, 0, -10), new VoxelValue(0, 15)));
            column.SetChunk(-2, new VoxelChunk(new Point3(10, -2, -10), new VoxelValue(1)));
            VoxelChunk dense = new(new Point3(10, -1, -10));
            dense.SetCell(8, 6, 7, new VoxelValue(4095));
            dense.SetCell(7, 15, 7, new VoxelValue(2));
            column.SetChunk(-1, dense);

            Assert.True(column.TryGetTopmostBlock(8, 7, out int y));
            Assert.Equal(-10, y);
            Assert.True(column.TryGetTopmostBlock(8, 8, out y));
            Assert.Equal(-17, y);
            column.SetChunk(-2, null);
            Assert.False(column.TryGetTopmostBlock(8, 8, out _));
        }

        [Fact]
        public void ParkedSectionsPreserveBlockValuesAndExplicitAir() {
            VoxelSectionArchive archive = new(new Point2(-2, 4), -1, 2);
            byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
            VoxelChunk chunk = new(new Point3(-2, -1, 4));
            VoxelValue block = new(4095, 13, 131_081);
            Span<VoxelValue> shaft = stackalloc VoxelValue[VoxelChunk.Size + 1];
            shaft.Fill(block);
            chunk.SetCell(71, block);
            chunk.SetCell(4, 15, 0, new VoxelValue(0, 15));
            chunk.SetCell(5, 15, 0, block);
            Assert.False(archive.TryRestore(-1, out _));
            Assert.False(archive.TryFindTopmostBlock(-1, 4, 0, out int top));
            Assert.Equal(-1, top);
            Assert.False(archive.TryCopyShaft(-1, 4, 0, shaft));
            Assert.Equal(block, shaft[0]);
            Assert.False(archive.TryGetUniformValue(-1, out _));

            archive.Park(-1, chunk, scratch);
            archive.Park(0, null, scratch);

            Assert.False(archive.TryGetUniformValue(-1, out _));
            Assert.True(archive.TryCopyShaft(-1, 4, 0, shaft));
            for (int y = 0; y < VoxelChunk.Size; y++) {
                Assert.Equal(chunk.GetCell(4, y, 0), shaft[y]);
            }
            Assert.Equal(block, shaft[^1]);
            Assert.True(archive.TryGetUniformValue(0, out VoxelValue empty));
            Assert.Equal(default, empty);
            Assert.True(archive.TryCopyShaft(0, 4, 0, shaft));
            Assert.True(shaft[..^1].SequenceEqual(new VoxelValue[VoxelChunk.Size]));
            Assert.Equal(block, shaft[^1]);
            Assert.Equal(block, archive.ReadCell(-1, 71));
            Assert.True(archive.TryFindTopmostBlock(-1, 4, 0, out top));
            Assert.Equal(7, top);
            Assert.True(archive.TryFindTopmostBlock(-1, 5, 0, out top));
            Assert.Equal(15, top);
            Assert.True(archive.TryFindTopmostBlock(-1, 3, 0, out top));
            Assert.Equal(-1, top);
            Assert.True(archive.TryFindTopmostBlock(0, 4, 0, out top));
            Assert.Equal(-1, top);
            Assert.True(archive.TryRestore(-1, out VoxelChunk restored));
            Assert.Equal(block, restored.GetCell(71));
            Assert.True(archive.TryRestore(0, out VoxelChunk air));
            Assert.Null(air);

            archive.Release(-1);
            Assert.False(archive.TryRestore(-1, out _));
            Assert.False(archive.TryFindTopmostBlock(-1, 4, 0, out _));

            VoxelValue litAir = new(0, 15, VoxelValue.MaximumData);
            archive.Park(0, new VoxelChunk(new Point3(-2, 0, 4), litAir), scratch);
            Assert.True(archive.TryFindTopmostBlock(0, 4, 0, out top));
            Assert.Equal(-1, top);
            Assert.True(archive.TryGetUniformValue(0, out VoxelValue uniform));
            Assert.Equal(litAir, uniform);
            Assert.True(archive.TryCopyShaft(0, 4, 0, shaft));
            for (int y = 0; y < VoxelChunk.Size; y++) {
                Assert.Equal(litAir, shaft[y]);
            }
            Assert.Equal(block, shaft[^1]);
        }

        [Fact]
        public void IndexedArchiveFindsEveryCellAndRestoresAcrossRunBoundaries() {
            Point2 column = new(-3, 5);
            Point3 coordinates = new(column.X, -2, column.Y);
            VoxelSectionArchive archive = new(column, -2, 1);
            byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
            VoxelValue first = new(4095, 15, VoxelValue.MaximumData);
            VoxelChunk source = new(coordinates, first);
            System.Random random = new(91115);
            for (int index = 270; index < VoxelChunk.CellCount; index++) {
                source.SetCell(index, new VoxelValue(random.Next(4096), random.Next(16), random.Next(262144)));
            }
            for (int index = 270; index < 288; index++) {
                source.SetCell(index, new VoxelValue(0, 15));
            }

            archive.Park(coordinates.Y, source, scratch);
            Assert.Equal(first, archive.ReadCell(coordinates.Y, 256));
            Assert.Equal(source.GetCell(270), archive.ReadCell(coordinates.Y, 270));
            Assert.False(archive.TryGetUniformValue(coordinates.Y, out _));
            Assert.True(archive.TryRestore(coordinates.Y, out VoxelChunk restored));
            for (int i = 0; i < VoxelChunk.CellCount; i++) {
                int cell = (i * 733 + 113) & (VoxelChunk.CellCount - 1);
                VoxelValue expected = source.GetCell(cell);
                Assert.Equal(expected, archive.ReadCell(coordinates.Y, cell));
                Assert.Equal(expected, restored.GetCell(cell));
            }
            Span<VoxelValue> shaft = stackalloc VoxelValue[VoxelChunk.Size];
            for (int z = 0; z < VoxelChunk.Size; z++) {
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    int highest = VoxelChunk.Size - 1;
                    while (highest >= 0 && source.GetCell(x, highest, z).BlockId == 0) {
                        highest--;
                    }
                    Assert.True(archive.TryFindTopmostBlock(coordinates.Y, x, z, out int top));
                    Assert.Equal(highest, top);
                    Assert.True(archive.TryCopyShaft(coordinates.Y, x, z, shaft));
                    for (int y = 0; y < VoxelChunk.Size; y++) {
                        Assert.Equal(source.GetCell(x, y, z), shaft[y]);
                    }
                }
            }

            archive.Release(coordinates.Y);
            archive.Park(coordinates.Y, new VoxelChunk(coordinates, first), scratch);
            Assert.Equal(first, archive.ReadCell(coordinates.Y, VoxelChunk.CellCount - 1));
            Assert.True(archive.TryFindTopmostBlock(coordinates.Y, 15, 15, out int uniformTop));
            Assert.Equal(15, uniformTop);
        }

        [Theory]
        [InlineData(-2, 0, 0, "sectionY")]
        [InlineData(int.MaxValue, 0, 0, "sectionY")]
        [InlineData(-1, -1, 0, "localX")]
        [InlineData(-1, 16, 0, "localX")]
        [InlineData(-1, 0, -1, "localZ")]
        [InlineData(-1, 0, 16, "localZ")]
        public void ArchiveTopmostBlockRejectsInvalidCoordinates(int section, int x, int z, string parameter) {
            VoxelSectionArchive archive = new(new Point2(0, 0), -1, 1);

            Assert.Throws<ArgumentOutOfRangeException>(parameter, () => archive.TryFindTopmostBlock(section, x, z, out _));
            Assert.Throws<ArgumentOutOfRangeException>(parameter, () => archive.TryCopyShaft(section, x, z, new VoxelValue[VoxelChunk.Size]));
        }

        [Fact]
        public void ArchiveShaftRequiresEnoughSpaceAndUniformLookupValidatesItsSlot() {
            VoxelSectionArchive archive = new(Point2.Zero, -1, 1);
            Assert.Throws<ArgumentOutOfRangeException>("cells", () => archive.TryCopyShaft(-1, 0, 0, new VoxelValue[VoxelChunk.Size - 1]));
            Assert.Throws<ArgumentOutOfRangeException>("sectionY", () => archive.TryGetUniformValue(0, out _));
        }
    }
}
