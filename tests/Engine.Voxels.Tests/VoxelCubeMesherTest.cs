using Engine;
using Engine.Voxels;
using Xunit;

namespace Engine.Voxels.Tests {
    public class VoxelCubeMesherTest {
        [Fact]
        public void EmitsOnlyVisibleFacesAndQueriesAcrossSectionBoundaries() {
            Point3 cell = new(-16, 15, 15);
            RecordingMeshTarget target = new();

            VoxelCubeMesher.EmitVisibleFaces(cell, ref target);

            Assert.Equal(new Point3(-1, 0, 1), target.NeighborChunks[0]);
            Assert.Equal(new Point3(-1, 0, 0), target.NeighborChunks[1]);
            Assert.Equal(new Point3(-1, 0, 0), target.NeighborChunks[2]);
            Assert.Equal(new Point3(-2, 0, 0), target.NeighborChunks[3]);
            Assert.Equal(new Point3(-1, 1, 0), target.NeighborChunks[4]);
            Assert.Equal(new Point3(-1, 0, 0), target.NeighborChunks[5]);
            Assert.Equal(new[] { 0, 3, 4 }, target.EmittedFaces);
        }

        [Theory]
        [InlineData(0, true)]
        [InlineData(1, true)]
        [InlineData(2, false)]
        [InlineData(3, false)]
        [InlineData(4, false)]
        [InlineData(5, true)]
        public void PreservesCornerOrderAndSupportsBothTriangleWindings(int face, bool reversesLegacyIndices) {
            Point3 cell = new(-9, 25, -33);
            const int start = 17;
            Span<Point3> vertices = stackalloc Point3[VoxelCubeMesher.VerticesPerFace];
            Span<int> indices = stackalloc int[VoxelCubeMesher.IndicesPerFace];
            VoxelCubeMesher.WriteVertices(cell, face, vertices);
            VoxelCubeMesher.WriteIndices(face, start, indices, clockwise: true);

            int[] expected = reversesLegacyIndices
                ? [start, start + 2, start + 1, start + 2, start, start + 3]
                : [start, start + 1, start + 2, start + 2, start + 3, start];
            Assert.Equal(expected, indices.ToArray());
            Assert.Equal(-VoxelFace.GetOffset(face), TriangleNormal(vertices, indices, start));

            VoxelCubeMesher.WriteIndices(face, start, indices);
            Assert.Equal(VoxelFace.GetOffset(face), TriangleNormal(vertices, indices, start));
        }

        static Point3 TriangleNormal(ReadOnlySpan<Point3> vertices, ReadOnlySpan<int> indices, int start) {
            Point3 a = vertices[indices[0] - start];
            Point3 b = vertices[indices[1] - start];
            Point3 c = vertices[indices[2] - start];
            return Point3.Cross(b - a, c - a);
        }

        private struct RecordingMeshTarget() : IVoxelCubeMeshTarget {
            public readonly Point3[] NeighborChunks = new Point3[VoxelFace.Count];

            public readonly List<int> EmittedFaces = [];

            public readonly bool ShouldEmitFace(int face, Point3 neighbor) {
                Point3 chunk = VoxelChunk.GetChunkCoordinates(neighbor);
                NeighborChunks[face] = chunk;
                return chunk != new Point3(-1, 0, 0);
            }

            public readonly void EmitFace(int face) => EmittedFaces.Add(face);
        }
    }
}
