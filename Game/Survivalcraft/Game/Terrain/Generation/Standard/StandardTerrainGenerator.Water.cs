using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void PropagateFluidsDownwards(TerrainColumn chunk) {
            lock (chunk.SectionMutationLock) {
                // 列顶没有流体输入，可以跳过连续的空分段。下方空分段仍可能被流体填充。
                int sectionY = TerrainColumn.SlicesCount - 1;
                while (sectionY >= 0 && chunk.GetStoredVoxelChunk(sectionY) == null) {
                    sectionY--;
                }
                if (sectionY < 0) {
                    return;
                }

                Span<int> blockAbove = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
                blockAbove.Clear();
                PropagateFluidsDownwards(chunk, 0, (sectionY + 1) * VoxelChunk.Size, blockAbove);
            }
        }

        internal void PropagateFluidsDownwards(TerrainColumn chunk, int bottomY, int topYExclusive, Span<int> blockAbove) {
            ArgumentOutOfRangeException.ThrowIfNegative(bottomY);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(topYExclusive, TerrainColumn.Height);
            ArgumentOutOfRangeException.ThrowIfLessThan(blockAbove.Length, TerrainColumn.Size * TerrainColumn.Size);
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int index = x + z * TerrainColumn.Size;
                    FluidColumn column = new(chunk, TerrainColumn.CalculateCellIndex(x, 0, z), m_registry);
                    blockAbove[index] = VoxelFluid.PropagateDown(ref column, bottomY, topYExclusive, blockAbove[index]);
                }
            }
        }

        readonly struct FluidColumn(TerrainColumn chunk, int start, BlockRegistrySnapshot registry) : IVoxelFluidColumn {
            public int GetBlockId(int y) => Terrain.ExtractContents(chunk.GetCellValueFast(start + y));

            public bool IsFluid(int blockId) => registry.FluidBlocks[blockId] != null;

            public void Fill(int y, int fluidBlockId) => chunk.SetCellValueFast(start + y, fluidBlockId);
        }

        public virtual void UpdateFluidIsTop(TerrainColumn chunk) {
            Span<int> blockAbove = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
            blockAbove.Clear();
            UpdateFluidIsTop(chunk, 0, TerrainColumn.Height, blockAbove);
        }

        internal void UpdateFluidIsTop(TerrainColumn chunk, int bottomY, int topYExclusive, Span<int> blockAbove) {
            ArgumentOutOfRangeException.ThrowIfNegative(bottomY);
            ArgumentOutOfRangeException.ThrowIfLessThan(topYExclusive, bottomY);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(topYExclusive, TerrainColumn.Height);
            ArgumentOutOfRangeException.ThrowIfLessThan(blockAbove.Length, TerrainColumn.Size * TerrainColumn.Size);
            if (topYExclusive == bottomY) {
                return;
            }

            Span<int> shafts = blockAbove[..(TerrainColumn.Size * TerrainColumn.Size)];
            int firstSection = bottomY >> VoxelChunk.SizeBits;
            int lastSection = (topYExclusive - 1) >> VoxelChunk.SizeBits;
            // 跳过同质分段时依赖其方块类型稳定，与普通方块修改使用同一把锁。
            lock (chunk.SectionMutationLock) {
                for (int sectionY = lastSection; sectionY >= firstSection; sectionY--) {
                    VoxelChunk section = chunk.GetStoredVoxelChunk(sectionY);
                    if (section == null) {
                        shafts.Clear();
                        continue;
                    }
                    bool uniform = section.TryGetUniformValue(out VoxelValue uniformValue);
                    if (uniform && m_registry.FluidBlocks[uniformValue.BlockId] == null) {
                        shafts.Fill(uniformValue.BlockId);
                        continue;
                    }

                    int sectionBottom = sectionY * VoxelChunk.Size;
                    int lastCellY = Math.Min(topYExclusive - sectionBottom, VoxelChunk.Size) - 1;
                    // 同质流体只有所处理区间的最上层可能接触非流体。
                    int firstCellY = uniform ? lastCellY : Math.Max(bottomY - sectionBottom, 0);
                    for (int shaft = 0; shaft < shafts.Length; shaft++) {
                        int above = shafts[shaft];
                        int cellIndex = shaft * VoxelChunk.Size + lastCellY;
                        int endCellIndex = shaft * VoxelChunk.Size + firstCellY;
                        while (cellIndex >= endCellIndex) {
                            VoxelValue value = section.GetCell(cellIndex);
                            int block = value.BlockId;
                            if (block != above && m_registry.FluidBlocks[block] != null && m_registry.FluidBlocks[above] == null) {
                                int data = FluidBlock.SetIsTop(value.Data, true);
                                section.SetCell(cellIndex, new VoxelValue(block, data: data));
                            }
                            above = block;
                            cellIndex--;
                        }
                        shafts[shaft] = above;
                    }
                }
            }
        }
    }
}
