using System.Runtime.CompilerServices;

namespace Engine.Voxels.Meshing {
    public static class VoxelFace {
        public const int Count = 6;

        // 面编号依次对应 +Z、+X、-Z、-X、+Y、-Y。
        static readonly Point3[] s_offsets = [new(0, 0, 1), new(1, 0, 0), new(0, 0, -1), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)];

        static readonly Vector3[] s_normals = [
            new(0f, 0f, 1f), new(1f, 0f, 0f), new(0f, 0f, -1f), new(-1f, 0f, 0f), new(0f, 1f, 0f), new(0f, -1f, 0f)
        ];

        static ReadOnlySpan<int> OppositeFaces => [2, 3, 0, 1, 5, 4];

        static ReadOnlySpan<int> TangentFaces => [
            1, 4, 3, 5,
            4, 0, 5, 2,
            4, 1, 5, 3,
            0, 4, 2, 5,
            0, 1, 2, 3,
            1, 0, 3, 2
        ];

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int GetOpposite(int face) => OppositeFaces[face];

        public static Point3 GetOffset(int face) => s_offsets[face];

        public static Vector3 GetNormal(int face) => s_normals[face];

        public static ReadOnlySpan<int> GetTangents(int face) => TangentFaces.Slice(face * 4, 4);

        // 最大面编号包含在查找范围内。
        public static int FromOffset(Point3 offset, int maximumFace = Count - 1) {
            for (int face = 0; face <= maximumFace; face++) {
                if (s_offsets[face] == offset) {
                    return face;
                }
            }
            throw new InvalidOperationException("Invalid voxel face offset.");
        }

        public static int FromNormal(Vector3 normal, int maximumFace = Count - 1) {
            float bestDot = float.NegativeInfinity;
            int bestFace = 0;
            for (int face = 0; face <= maximumFace; face++) {
                float dot = Vector3.Dot(s_normals[face], normal);
                if (dot > bestDot) {
                    bestFace = face;
                    bestDot = dot;
                }
            }
            return bestFace;
        }

        public static Vector3 GetCenter(Point3 cell, int face, float offset = 0f) =>
            new Vector3(cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f) + GetNormal(face) * (0.5f + offset);

        public static void WriteQuad(Point3 cell, int face, Span<Vector3> vertices, float size = 1f, float offset = 0f) {
            if (vertices.Length < 4) {
                throw new ArgumentException("A voxel quad requires four vertices.", nameof(vertices));
            }
            float halfSize = size * 0.5f;
            Vector3 center = GetCenter(cell, face, offset);
            ReadOnlySpan<int> tangents = GetTangents(face);
            Vector3 tangent1 = GetNormal(tangents[0]) * halfSize;
            Vector3 tangent2 = GetNormal(tangents[1]) * halfSize;
            vertices[0] = center - tangent1 - tangent2;
            vertices[1] = center + tangent1 - tangent2;
            vertices[2] = center + tangent1 + tangent2;
            vertices[3] = center - tangent1 + tangent2;
        }
    }
}
