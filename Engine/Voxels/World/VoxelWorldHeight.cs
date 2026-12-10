namespace Engine.Voxels.World {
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

        // 单元格范围包含两端。先裁切可用高度，再转换为区块坐标。
        public bool TryGetChunkBounds(Point3 minCell, Point3 maxCell, out Point3 minChunk, out Point3 maxChunk) {
            if (minCell.X > maxCell.X || minCell.Y > maxCell.Y || minCell.Z > maxCell.Z) {
                throw new ArgumentOutOfRangeException(nameof(maxCell), "Maximum cell coordinates must be at or above the minimum.");
            }

            int bottom = Math.Max(minCell.Y, MinY);
            int top = Math.Min(maxCell.Y, MaxY);
            if (bottom > top) {
                minChunk = default;
                maxChunk = default;
                return false;
            }

            minChunk = VoxelChunk.GetChunkCoordinates(new Point3(minCell.X, bottom, minCell.Z));
            maxChunk = VoxelChunk.GetChunkCoordinates(new Point3(maxCell.X, top, maxCell.Z));
            return true;
        }
    }
}
