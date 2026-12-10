using System.Runtime.CompilerServices;

namespace Engine.Voxels.Meshing {
    public interface IVoxelCubeMeshTarget {
        bool ShouldEmitFace(int face, Point3 neighbor);

        void EmitFace(int face);
    }

    public static class VoxelCubeMesher {
        public const int VerticesPerFace = 4;
        public const int IndicesPerFace = 6;

        static readonly Point3[] s_cornerOffsets = [
            new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1),
            new(1, 0, 0), new(1, 1, 0), new(1, 1, 1), new(1, 0, 1),
            new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0),
            new(0, 0, 0), new(0, 1, 0), new(0, 1, 1), new(0, 0, 1),
            new(0, 1, 0), new(1, 1, 0), new(1, 1, 1), new(0, 1, 1),
            new(0, 0, 0), new(1, 0, 0), new(1, 0, 1), new(0, 0, 1)
        ];

        // 使用世界坐标查询邻居，跨越区块边界时仍由同一可见性规则判断。
        public static void EmitVisibleFaces<TTarget>(Point3 cell, ref TTarget target) where TTarget : struct, IVoxelCubeMeshTarget {
            for (int face = 0; face < VoxelFace.Count; face++) {
                if (target.ShouldEmitFace(face, cell + VoxelFace.GetOffset(face))) {
                    target.EmitFace(face);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ReadOnlySpan<Point3> GetCornerOffsets(int face) => s_cornerOffsets.AsSpan(face * VerticesPerFace, VerticesPerFace);

        public static void WriteVertices(Point3 cell, int face, Span<Point3> vertices) {
            ArgumentOutOfRangeException.ThrowIfLessThan(vertices.Length, VerticesPerFace);
            ReadOnlySpan<Point3> offsets = GetCornerOffsets(face);
            for (int i = 0; i < VerticesPerFace; i++) {
                vertices[i] = cell + offsets[i];
            }
        }

        public static void WriteIndices(int face, int vertexStart, Span<int> indices, bool clockwise = false) {
            ArgumentOutOfRangeException.ThrowIfLessThan(indices.Length, IndicesPerFace);
            bool reverse = clockwise == (face is 0 or 1 or 5);
            indices[0] = vertexStart;
            indices[1] = vertexStart + (reverse ? 2 : 1);
            indices[2] = vertexStart + (reverse ? 1 : 2);
            indices[3] = vertexStart + 2;
            indices[4] = vertexStart + (reverse ? 0 : 3);
            indices[5] = vertexStart + (reverse ? 3 : 0);
        }
    }
}
