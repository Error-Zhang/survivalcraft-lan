namespace Engine.Voxels {
    // 世界的最小和最大可用方块高度都包含在范围内。
    public readonly record struct VoxelWorldHeight {
        public VoxelWorldHeight(int minY, int maxY) {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxY, minY, nameof(maxY));
            MinY = minY;
            MaxY = maxY;
        }

        public int MinY { get; }

        public int MaxY { get; }

        public int FirstChunkY => MinY >> VoxelChunk.SizeBits;

        public int LastChunkY => MaxY >> VoxelChunk.SizeBits;

        public bool ContainsCell(int y) => y >= MinY && y <= MaxY;

        // 高度范围可以只覆盖边界区块的一部分。
        public bool IntersectsChunk(int chunkY) => chunkY >= FirstChunkY && chunkY <= LastChunkY;
    }
}
