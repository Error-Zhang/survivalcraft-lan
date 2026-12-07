using System.Numerics;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void PropagateFluidsDownwards(TerrainColumn chunk) => PropagateFluidsDownwards(chunk, AllBaseSections);

        internal void PropagateFluidsDownwards(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (sectionMask == 0) {
                return;
            }
            lock (chunk.SectionMutationLock) {
                // 列顶没有流体输入，可以跳过连续的空分段。下方空分段仍可能被流体填充。
                int firstSection = BitOperations.TrailingZeroCount(sectionMask);
                int sectionY = TerrainColumn.SlicesCount - 1;
                while (sectionY >= firstSection && chunk.GetStoredVoxelChunk(sectionY) == null) {
                    sectionY--;
                }
                if (sectionY < firstSection) {
                    return;
                }

                Span<int> carry = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
                carry.Clear();
                PropagateSectionRange(chunk, firstSection, sectionY + 1, carry, sectionMask);
            }
        }

        // 调用方按从高到低的顺序交接 carry。区段掩码只控制写入。
        internal void PropagateFluidsDownwards(TerrainColumn chunk, int firstSection, int lastSectionExclusive, Span<int> carry, uint sectionMask) {
            ArgumentOutOfRangeException.ThrowIfNegative(firstSection);
            ArgumentOutOfRangeException.ThrowIfLessThan(lastSectionExclusive, firstSection);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(lastSectionExclusive, TerrainColumn.SlicesCount);
            ArgumentOutOfRangeException.ThrowIfLessThan(carry.Length, TerrainColumn.Size * TerrainColumn.Size, nameof(carry));
            lock (chunk.SectionMutationLock) {
                PropagateSectionRange(chunk, firstSection, lastSectionExclusive, carry, sectionMask);
            }
        }

        void PropagateSectionRange(TerrainColumn chunk, int firstSection, int lastSectionExclusive, Span<int> carry, uint sectionMask) {
            ReadOnlySpan<FluidBlock> fluidKinds = m_registry.FluidBlocks.AsSpan();
            for (int sectionY = lastSectionExclusive - 1; sectionY >= firstSection; sectionY--) {
                Point3 coordinates = new(chunk.Coords.X, sectionY, chunk.Coords.Y);
                VoxelChunk previous = chunk.GetStoredVoxelChunk(sectionY);
                bool writeCells = (sectionMask & (1u << sectionY)) != 0;
                VoxelChunk current = VoxelFluid.PropagateSectionDown(coordinates, previous, fluidKinds, carry, writeCells);
                if (!ReferenceEquals(previous, current)) {
                    chunk.SetGeneratedSection(sectionY, current);
                }
            }
        }

        public virtual void UpdateFluidIsTop(TerrainColumn chunk) => UpdateFluidIsTop(chunk, AllBaseSections);

        internal void UpdateFluidIsTop(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (sectionMask == 0) {
                return;
            }
            int firstSection = BitOperations.TrailingZeroCount(sectionMask);
            int lastSection = BitOperations.Log2(sectionMask);
            Span<int> blockAbove = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
            lock (chunk.SectionMutationLock) {
                ReadFluidTopBoundary(chunk, lastSection + 1, blockAbove);
                UpdateFluidIsTop(chunk, firstSection * VoxelChunk.Size, (lastSection + 1) * VoxelChunk.Size, blockAbove, sectionMask);
            }
        }

        internal void UpdateFluidIsTop(TerrainColumn chunk, int bottomY, int topYExclusive, Span<int> blockAbove) {
            ArgumentOutOfRangeException.ThrowIfNegative(bottomY);
            ArgumentOutOfRangeException.ThrowIfLessThan(topYExclusive, bottomY);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(topYExclusive, TerrainColumn.Height);
            ArgumentOutOfRangeException.ThrowIfLessThan(blockAbove.Length, TerrainColumn.Size * TerrainColumn.Size);
            if (topYExclusive == bottomY) {
                return;
            }

            lock (chunk.SectionMutationLock) {
                UpdateFluidIsTop(chunk, bottomY, topYExclusive, blockAbove[..(TerrainColumn.Size * TerrainColumn.Size)], AllBaseSections);
            }
        }

        void UpdateFluidIsTop(TerrainColumn chunk, int bottomY, int topYExclusive, Span<int> shafts, uint sectionMask) {
            int firstSection = bottomY >> VoxelChunk.SizeBits;
            int lastSection = (topYExclusive - 1) >> VoxelChunk.SizeBits;
            ReadOnlySpan<FluidBlock> fluids = m_registry.FluidBlocks.AsSpan();
            // 调用方持有分段写锁，可以直接读取稠密缓冲区。
            for (int sectionY = lastSection; sectionY >= firstSection; sectionY--) {
                if ((sectionMask & (1u << sectionY)) == 0) {
                    if (sectionY > firstSection && (sectionMask & (1u << (sectionY - 1))) != 0) {
                        ReadFluidTopBoundary(chunk, sectionY, shafts);
                    }
                    continue;
                }
                VoxelChunk section = chunk.GetStoredVoxelChunk(sectionY);
                if (section == null) {
                    shafts.Clear();
                    continue;
                }
                int sectionBottom = sectionY * VoxelChunk.Size;
                int lastCellY = Math.Min(topYExclusive - sectionBottom, VoxelChunk.Size) - 1;
                ReadOnlySpan<VoxelValue> cells = section.GetDenseCells(out VoxelValue uniform);
                if (cells.IsEmpty) {
                    // 同质流体只有所处理区间的最上层可能接触非流体。
                    if (fluids[uniform.BlockId] != null) {
                        VoxelValue surface = new(uniform.BlockId, data: FluidBlock.SetIsTop(uniform.Data, true));
                        for (int shaft = 0; shaft < shafts.Length; shaft++) {
                            if (fluids[shafts[shaft]] == null) {
                                section.SetCell(shaft * VoxelChunk.Size + lastCellY, surface);
                            }
                        }
                    }
                    shafts.Fill(uniform.BlockId);
                    continue;
                }

                int firstCellY = Math.Max(bottomY - sectionBottom, 0);
                MarkDenseFluidTops(section, cells, firstCellY, lastCellY, shafts, fluids);
            }
        }

        static void MarkDenseFluidTops(VoxelChunk section, ReadOnlySpan<VoxelValue> cells, int firstCellY, int lastCellY,
            Span<int> shafts, ReadOnlySpan<FluidBlock> fluids) {
            for (int shaft = 0; shaft < shafts.Length; shaft++) {
                int above = shafts[shaft];
                bool? fluidAbove = null;
                int start = shaft * VoxelChunk.Size;
                for (int index = start + lastCellY; index >= start + firstCellY; index--) {
                    VoxelValue value = cells[index];
                    int block = value.BlockId;
                    if (block == above) {
                        continue;
                    }
                    bool fluid = fluids[block] != null;
                    if (fluid && !(fluidAbove ?? fluids[above] != null)) {
                        section.SetCell(index, new VoxelValue(block, data: FluidBlock.SetIsTop(value.Data, true)));
                    }
                    above = block;
                    fluidAbove = fluid;
                }
                shafts[shaft] = above;
            }
        }

        // 较低区段的顶部只依赖紧邻的上一格。
        static void ReadFluidTopBoundary(TerrainColumn chunk, int sectionY, Span<int> shafts) {
            VoxelChunk section = sectionY < TerrainColumn.SlicesCount ? chunk.GetStoredVoxelChunk(sectionY) : null;
            if (section == null) {
                shafts.Clear();
                return;
            }

            ReadOnlySpan<VoxelValue> cells = section.GetDenseCells(out VoxelValue uniform);
            if (cells.IsEmpty) {
                shafts.Fill(uniform.BlockId);
            }
            else {
                for (int shaft = 0; shaft < shafts.Length; shaft++) {
                    shafts[shaft] = cells[shaft * VoxelChunk.Size].BlockId;
                }
            }
        }
    }
}
