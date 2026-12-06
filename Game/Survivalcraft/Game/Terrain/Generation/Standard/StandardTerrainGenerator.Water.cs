using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void PropagateFluidsDownwards(TerrainColumn chunk) {
            Span<int> blockAbove = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
            blockAbove.Clear();
            PropagateFluidsDownwards(chunk, 0, TerrainColumn.Height, blockAbove);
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
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int shaft = x + z * TerrainColumn.Size;
                    int above = blockAbove[shaft];
                    int start = TerrainColumn.CalculateCellIndex(x, 0, z);
                    for (int y = topYExclusive - 1; y >= bottomY; y--) {
                        long value = chunk.GetCellValueFast(start + y);
                        int block = Terrain.ExtractContents(value);
                        if (block != above && m_registry.FluidBlocks[block] != null && m_registry.FluidBlocks[above] == null) {
                            int data = FluidBlock.SetIsTop(Terrain.ExtractData(value), true);
                            chunk.SetCellValueFast(start + y, Terrain.MakeBlockValue(block, 0, data));
                        }
                        above = block;
                    }
                    blockAbove[shaft] = above;
                }
            }
        }
    }
}
