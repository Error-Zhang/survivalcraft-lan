using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        static int GetFeatureTop(TerrainColumn chunk, TerrainBrush plan, ReadOnlySpan<short> plannedTops, int x, int z) {
            int top = chunk.CalculateTopmostCellHeight(x, z);
            if (plan == null) {
                return top;
            }
            top = Math.Max(top, plannedTops[x + z * TerrainColumn.Size]);
            while (top > 0 && GetFeatureBlock(chunk, plan, x, top, z) == BuiltInBlocks.Air) {
                top--;
            }
            return top;
        }

        static int GetFeatureBlock(TerrainColumn chunk, TerrainBrush plan, int x, int y, int z) =>
            Terrain.ExtractContents(plan?.GetValue(x, y - FeatureBrushOriginY, z) ?? chunk.GetCellValueFast(x, y, z));

        static void WriteFeatureCell(TerrainBrush plan, Span<short> plannedTops, int x, int y, int z, long value) {
            // 刷子使用有符号字节表示相对坐标，居中后覆盖地形的全部高度。
            plan.AddCell(x, y - FeatureBrushOriginY, z, value);
            int shaft = x + z * TerrainColumn.Size;
            plannedTops[shaft] = (short)Math.Max(plannedTops[shaft], y);
        }

        internal static void ApplyFeatureBrush(TerrainColumn chunk, uint sectionMask, TerrainBrush plan) {
            if (sectionMask == AllBaseSections) {
                plan.PaintFast(chunk, chunk.Origin.X, FeatureBrushOriginY, chunk.Origin.Y);
                return;
            }
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                if ((sectionMask & (1u << sectionY)) != 0) {
                    int bottomY = sectionY * TerrainColumn.SliceHeight;
                    plan.PaintFast(chunk, chunk.Origin.X, FeatureBrushOriginY, chunk.Origin.Y, bottomY, bottomY + TerrainColumn.SliceHeight);
                }
            }
        }

        ref struct MaskedVegetationWrites {
            readonly TerrainColumn m_column;
            readonly uint m_sectionMask;
            readonly Span<short> m_skippedTops;
            TerrainBrush m_skipped;

            public MaskedVegetationWrites(TerrainColumn column, uint sectionMask, Span<short> skippedTops = default) {
                m_column = column;
                m_sectionMask = sectionMask;
                m_skippedTops = skippedTops;
                m_skipped = null;
            }

            public long GetValue(int x, int y, int z) =>
                m_skipped?.GetValue(x, y - FeatureBrushOriginY, z) ?? m_column.GetCellValueFast(x, y, z);

            public int GetBlock(int x, int y, int z) => Terrain.ExtractContents(GetValue(x, y, z));

            public int GetTop(int x, int z, int maximumY) {
                int top = m_column.CalculateTopmostCellHeight(x, z, maximumY);
                if (m_skipped != null) {
                    top = Math.Max(top, Math.Min(maximumY, m_skippedTops[x + z * TerrainColumn.Size]));
                    while (top > 0 && GetBlock(x, top, z) == BuiltInBlocks.Air) {
                        top--;
                    }
                }
                return top;
            }

            public void SetValue(int x, int y, int z, long value) {
                if ((m_sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                    m_column.SetCellValueFast(x, y, z, value);
                    return;
                }
                // 后续种植仍会读取先前写入的方块，即使所在区段未选中。
                (m_skipped ??= new()).AddCell(x, y - FeatureBrushOriginY, z, value);
                if (!m_skippedTops.IsEmpty) {
                    int shaft = x + z * TerrainColumn.Size;
                    m_skippedTops[shaft] = (short)Math.Max(m_skippedTops[shaft], y);
                }
            }
        }
    }
}
