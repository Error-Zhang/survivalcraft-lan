using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelFaceTest {
        [Theory]
        [InlineData(0, 0, 0, 1, 2)]
        [InlineData(1, 1, 0, 0, 3)]
        [InlineData(2, 0, 0, -1, 0)]
        [InlineData(3, -1, 0, 0, 1)]
        [InlineData(4, 0, 1, 0, 5)]
        [InlineData(5, 0, -1, 0, 4)]
        public void ResolvesAllFacesAndOpposites(int face, int x, int y, int z, int opposite) {
            Point3 direction = new(x, y, z);
            Vector3 normal = new(x, y, z);

            Assert.Equal(direction, VoxelFace.GetOffset(face));
            Assert.Equal(normal, VoxelFace.GetNormal(face));
            Assert.Equal(opposite, VoxelFace.GetOpposite(face));
            Assert.Equal(face, VoxelFace.GetOpposite(opposite));
            Assert.Equal(face, VoxelFace.FromOffset(direction));
            Assert.Equal(face, VoxelFace.FromNormal(normal));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void ProducesAnOutwardFacingQuad(int face) {
            Point3 cell = new(-3, 7, -2);
            Span<Vector3> vertices = stackalloc Vector3[4];
            VoxelFace.WriteQuad(cell, face, vertices);

            Vector3 normal = VoxelFace.GetNormal(face);
            Assert.Equal(normal, Vector3.Cross(vertices[1] - vertices[0], vertices[2] - vertices[0]));
            Vector3 center = VoxelFace.GetCenter(cell, face);
            foreach (Vector3 vertex in vertices) {
                Assert.Equal(0f, Vector3.Dot(vertex - center, normal));
            }

        }
    }
}
