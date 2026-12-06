using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests {
    public class CellFaceGeometryTest {
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void UsesVoxelFaceDirectionsAndTriangleOrder(int face) {
            Point3 cell = new(-3, 7, -2);
            CellFace cellFace = new(cell, face);
            Span<Vector3> vertices = stackalloc Vector3[4];
            VoxelFace.WriteQuad(cell, face, vertices);

            Assert.Equal(face, CellFace.Point3ToFace(VoxelFace.GetOffset(face)));
            Assert.Equal(vertices.ToArray(), cellFace.GetFourVertices());
            Assert.Equal(
                new[] { vertices[0], vertices[1], vertices[2], vertices[2], vertices[3], vertices[0] },
                cellFace.GetSixVertices()
            );
        }
    }
}
