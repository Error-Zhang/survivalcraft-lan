using Engine;
using Engine.Voxels;

namespace Game;

internal ref struct CaveWaterBoundary {
    internal const int FaceCount = 4;
    internal const int WordsPerShaft = TerrainColumn.Height / 64;
    internal const int WordsPerFace = TerrainColumn.Size * WordsPerShaft;

    internal delegate void SampleFace(Point2 coordinates, int face, Span<ulong> water);

    readonly Span<ulong> m_faces;
    readonly SampleFace m_sampleFace;
    readonly int m_seaLevel;
    int m_sampledFaces;

    public CaveWaterBoundary(Span<ulong> faces, SampleFace sampleFace, int seaLevel) {
        m_faces = faces;
        m_sampleFace = sampleFace;
        m_seaLevel = seaLevel;
    }

    public bool ContainsWater(TerrainColumn column, int x, int y, int z, int waterId) {
        if (TerrainColumn.IsShaftValid(x, z)) {
            return column.GetCellContentsFast(x, y, z) == waterId;
        }
        if (m_sampleFace == null) {
            long worldX = (long)column.Origin.X + x;
            long worldZ = (long)column.Origin.Y + z;
            return worldX is >= int.MinValue and <= int.MaxValue && worldZ is >= int.MinValue and <= int.MaxValue
                && (column.Terrain?.GetGenerationBlock((int)worldX, y, (int)worldZ) ?? BuiltInBlocks.Air) == waterId;
        }
        if (y > m_seaLevel) {
            return false;
        }

        // 四个邻接面按 +Z、+X、-Z、-X 排列。只在洞穴抵达该面时采样。
        int face = x < 0 ? 3 : x >= TerrainColumn.Size ? 1 : z < 0 ? 2 : 0;
        Span<ulong> heights = m_faces.Slice(face * WordsPerFace, WordsPerFace);
        int bit = 1 << face;
        if ((m_sampledFaces & bit) == 0) {
            Point3 offset = VoxelFace.GetOffset(face);
            Point2 neighbor = new(column.Coords.X + offset.X, column.Coords.Y + offset.Z);
            if (neighbor.X is >= VoxelChunk.MinimumChunkCoordinate and <= VoxelChunk.MaximumChunkCoordinate
                && neighbor.Y is >= VoxelChunk.MinimumChunkCoordinate and <= VoxelChunk.MaximumChunkCoordinate) {
                m_sampleFace(neighbor, VoxelFace.GetOpposite(face), heights);
            }
            else {
                heights.Clear();
            }
            m_sampledFaces |= bit;
        }
        int shaft = (face & 1) == 0 ? x : z;
        return (heights[shaft * WordsPerShaft + (y >> 6)] & (1UL << (y & 63))) != 0;
    }
}
