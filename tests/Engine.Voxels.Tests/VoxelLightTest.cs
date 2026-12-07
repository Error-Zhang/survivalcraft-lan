using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelLightTest {
        [Theory]
        [InlineData(15, 7, 3, 1, 11, true)]
        [InlineData(15, 11, 3, 1, 11, false)]
        [InlineData(15, 12, 3, 1, 11, false)]
        [InlineData(4, 0, 3, 1, 0, false)]
        [InlineData(5, 0, 3, 1, 1, true)]
        public void RaisesLightOnlyWhenTheAttenuatedLevelIsBrighter(
            int source, int current, int materialAttenuation, int distanceAttenuation, int expectedLight, bool increases
        ) {
            Assert.Equal(increases, VoxelLight.TryIncrease(source, current, materialAttenuation, distanceAttenuation, out int light));
            Assert.Equal(expectedLight, light);
        }

        [Theory]
        [InlineData(-4, -4, -2, false, true)]
        [InlineData(-3, -4, -2, true, true)]
        [InlineData(-2, -4, -2, true, false)]
        [InlineData(-4, -4, -4, false, false)]
        public void VisitsCardinalNeighborsWithinTheWorldHeight(int y, int minY, int maxY, bool visitsBelow, bool visitsAbove) {
            RecordingNeighborhood neighborhood = new();
            Point3 source = new(-16, y, 15);
            List<Point3> expected = [new(-17, y, 15), new(-15, y, 15), new(-16, y, 14), new(-16, y, 16)];
            if (visitsBelow) {
                expected.Add(new Point3(-16, y - 1, 15));
            }
            if (visitsAbove) {
                expected.Add(new Point3(-16, y + 1, 15));
            }
            VoxelLight.SpreadToNeighbors(ref neighborhood, source, 12, new VoxelWorldHeight(minY, maxY));

            Assert.Equal(expected, neighborhood.Cells.Select(item => item.Cell));
            Assert.All(neighborhood.Cells, item => Assert.Equal(12, item.Light));
        }

        [Fact]
        public void LightNeverWrapsAtTheHorizontalWorldEdges() {
            RecordingNeighborhood neighborhood = new();
            VoxelWorldHeight height = new(0, 1);
            Point3 edge = new(int.MinValue, 0, int.MaxValue);
            VoxelLight.SpreadToNeighbors(ref neighborhood, edge, 12, height);

            Point3[] expected = [new(int.MinValue + 1, 0, int.MaxValue), new(int.MinValue, 0, int.MaxValue - 1), new(int.MinValue, 1, int.MaxValue)];
            Assert.Equal(expected, neighborhood.Cells.Select(item => item.Cell));
            neighborhood.Cells.Clear();
            VoxelLight.SpreadToNeighbors(ref neighborhood, -Point3.UnitY, 12, height);
            Assert.Empty(neighborhood.Cells);
        }

        private struct RecordingNeighborhood() : IVoxelLightNeighborhood {
            public readonly List<(Point3 Cell, int Light)> Cells = [];

            public readonly void SpreadInto(int x, int y, int z, int sourceLight) => Cells.Add((new Point3(x, y, z), sourceLight));
        }
    }
}
