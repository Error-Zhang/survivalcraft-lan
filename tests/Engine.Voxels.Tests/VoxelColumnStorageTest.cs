using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelColumnStorageTest {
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
            chunk.SetCell(71, block);
            Assert.False(archive.TryRestore(-1, out _));

            archive.Park(-1, chunk, scratch);
            archive.Park(0, null, scratch);

            Assert.Equal(block, archive.ReadCell(-1, 71));
            Assert.True(archive.TryRestore(-1, out VoxelChunk restored));
            Assert.Equal(block, restored.GetCell(71));
            Assert.True(archive.TryRestore(0, out VoxelChunk air));
            Assert.Null(air);

            archive.Release(-1);
            Assert.False(archive.TryRestore(-1, out _));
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

            archive.Park(coordinates.Y, source, scratch);
            Assert.Equal(first, archive.ReadCell(coordinates.Y, 256));
            Assert.Equal(source.GetCell(270), archive.ReadCell(coordinates.Y, 270));
            Assert.True(archive.TryRestore(coordinates.Y, out VoxelChunk restored));
            for (int i = 0; i < VoxelChunk.CellCount; i++) {
                int cell = (i * 733 + 113) & (VoxelChunk.CellCount - 1);
                VoxelValue expected = source.GetCell(cell);
                Assert.Equal(expected, archive.ReadCell(coordinates.Y, cell));
                Assert.Equal(expected, restored.GetCell(cell));
            }

            archive.Release(coordinates.Y);
            archive.Park(coordinates.Y, new VoxelChunk(coordinates, first), scratch);
            Assert.Equal(first, archive.ReadCell(coordinates.Y, VoxelChunk.CellCount - 1));
        }
    }
}
