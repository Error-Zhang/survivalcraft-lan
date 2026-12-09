using Game;
using Xunit;

namespace Survivalcraft.UnitTests {
    public class TerrainColumnIndexTest {
        [Fact]
        public void OrderedIterationWrapsAndReflectsColumnRemoval() {
            using Terrain terrain = new();
            TerrainColumn last = terrain.AllocateColumn(-4, 8);
            TerrainColumn first = terrain.AllocateColumn(-2, -3);
            TerrainColumn middle = terrain.AllocateColumn(5, -3);

            Assert.Same(first, terrain.LoopColumns(-10, -3, false, out bool wrapped));
            Assert.False(wrapped);
            Assert.Same(middle, terrain.LoopColumns(-2, -3, true, out wrapped));
            Assert.False(wrapped);
            Assert.Same(first, terrain.LoopColumns(-4, 8, true, out wrapped));
            Assert.True(wrapped);

            terrain.FreeColumn(middle);
            Assert.Same(last, terrain.LoopColumns(-2, -3, true, out wrapped));
            Assert.False(wrapped);
        }

        [Theory]
        [InlineData(0, 0, 256, -1, -256, 1)]
        [InlineData(5, -4, -4, 12, -16, -9)]
        public void RemovingAColumnLeavesCollidingColumnsIndexed(int firstX, int firstZ, int secondX, int secondZ, int thirdX, int thirdZ) {
            using Terrain terrain = new();
            TerrainColumn first = terrain.AllocateColumn(firstX, firstZ);
            TerrainColumn second = terrain.AllocateColumn(secondX, secondZ);
            TerrainColumn third = terrain.AllocateColumn(thirdX, thirdZ);
            Assert.Equal(3, terrain.AllocatedColumns.Length);

            terrain.FreeColumn(first);

            Assert.Null(terrain.GetColumnAtCoords(firstX, firstZ));
            Assert.Same(second, terrain.GetColumnAtCoords(secondX, secondZ));
            Assert.Same(third, terrain.GetColumnAtCoords(thirdX, thirdZ));
            Assert.Equal(2, terrain.AllocatedColumns.Length);
            TerrainColumn replacement = terrain.AllocateColumn(firstX, firstZ);
            Assert.Same(replacement, terrain.GetColumnAtCoords(firstX, firstZ));
            Assert.Throws<InvalidOperationException>(() => terrain.FreeColumn(first));
            Assert.Same(replacement, terrain.GetColumnAtCoords(firstX, firstZ));
        }

        [Fact]
        public void StreamingAcrossManyCoordinatesKeepsResidentColumnsReachable() {
            using Terrain terrain = new();
            TerrainColumn resident = terrain.AllocateColumn(-15, -15);
            for (int i = 0; i < 1024; i++) {
                TerrainColumn passing = terrain.AllocateColumn(i, -i);
                Assert.Same(passing, terrain.GetColumnAtCoords(i, -i));
                terrain.FreeColumn(passing);
                Assert.Null(terrain.GetColumnAtCoords(i, -i));
            }

            Assert.Same(resident, terrain.GetColumnAtCoords(-15, -15));
            Assert.Single(terrain.AllocatedColumns);
        }

        [Fact]
        public void DisposeClearsColumnIndexesAndIsIdempotent() {
            Terrain terrain = new();
            TerrainColumn column = terrain.AllocateColumn(3, -4);

            terrain.Dispose();
            terrain.Dispose();

            Assert.Empty(terrain.AllocatedColumns);
            Assert.Null(terrain.GetColumnAtCoords(column.Coords));
            Assert.Null(terrain.LoopColumns(0, 0, false, out _));
            Assert.Null(column.Shafts);
            Assert.Throws<ObjectDisposedException>(() => terrain.AllocateColumn(1, 1));
        }
    }
}
