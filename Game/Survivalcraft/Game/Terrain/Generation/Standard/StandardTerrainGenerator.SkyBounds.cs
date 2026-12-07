using Engine.Voxels;

namespace Game;

public partial class StandardTerrainGenerator {
    const int SurfaceSearchCeiling = TerrainColumn.HeightMinusOne - 1;

    // 返回各竖列搜索共用的上界。混合区段可能仅在部分位置有地物，仍需逐列判断。
    internal static int FindSurfaceSearchCeiling(TerrainColumn column) {
        int highestSection = SurfaceSearchCeiling >> VoxelChunk.SizeBits;
        for (int sectionY = highestSection; sectionY >= 0; sectionY--) {
            VoxelChunk section = column.GetStoredVoxelChunk(sectionY);
            if (section != null && (!section.TryGetUniformValue(out VoxelValue value) || value.BlockId != BuiltInBlocks.Air)) {
                int lastY = ((sectionY + 1) << VoxelChunk.SizeBits) - 1;
                return Math.Min(SurfaceSearchCeiling, lastY);
            }
        }

        return -1;
    }
}
