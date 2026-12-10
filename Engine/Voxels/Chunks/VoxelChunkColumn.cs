namespace Engine.Voxels.Chunks {
    // 有界高度世界可以用连续的引用槽定位区块。空气区块按需创建。
    public sealed class VoxelChunkColumn {
        readonly Point2 m_coordinates;
        readonly int m_firstChunkY;
        readonly VoxelChunk[] m_chunks;

        public VoxelChunkColumn(Point2 coordinates, int firstChunkY, int chunkCount) {
            ArgumentOutOfRangeException.ThrowIfLessThan(firstChunkY, VoxelChunk.MinimumChunkCoordinate);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(firstChunkY, VoxelChunk.MaximumChunkCoordinate);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chunkCount);
            int maximumCount = VoxelChunk.MaximumChunkCoordinate - firstChunkY + 1;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(chunkCount, maximumCount);
            m_coordinates = coordinates;
            m_firstChunkY = firstChunkY;
            m_chunks = new VoxelChunk[chunkCount];
        }

        public VoxelValue GetCell(int chunkY, int cellIndex) {
            VoxelChunk chunk = GetChunk(chunkY);
            if (chunk != null) {
                return chunk.GetCell(cellIndex);
            }
            VoxelChunk.CheckIndex(cellIndex);
            return default;
        }

        public void SetCell(int chunkY, int cellIndex, VoxelValue value) {
            ref VoxelChunk slot = ref m_chunks[chunkY - m_firstChunkY];
            VoxelChunk chunk = Volatile.Read(ref slot);
            if (chunk == null) {
                VoxelChunk.CheckIndex(cellIndex);
                if (value == default) {
                    return;
                }
                VoxelChunk created = new(new Point3(m_coordinates.X, chunkY, m_coordinates.Y));
                chunk = Interlocked.CompareExchange(ref slot, created, null) ?? created;
            }
            chunk.SetCell(cellIndex, value);
        }

        public VoxelChunk GetChunk(int chunkY) => Volatile.Read(ref m_chunks[chunkY - m_firstChunkY]);

        public bool TryGetTopmostBlock(int localX, int localZ, out int worldY) =>
            TryGetTopmostBlock(localX, localZ, int.MaxValue, out worldY);

        // 从指定世界高度向下寻找最高方块，包含该高度。
        public bool TryGetTopmostBlock(int localX, int localZ, int maximumY, out int worldY) {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localX), (uint)VoxelChunk.Size, nameof(localX));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localZ), (uint)VoxelChunk.Size, nameof(localZ));
            int columnStart = (localZ * VoxelChunk.Size + localX) * VoxelChunk.Size;
            int maximumChunk = maximumY >> VoxelChunk.SizeBits;
            int maximumSlot = maximumChunk - m_firstChunkY;
            for (int slot = Math.Min(maximumSlot, m_chunks.Length - 1); slot >= 0; slot--) {
                VoxelChunk chunk = Volatile.Read(ref m_chunks[slot]);
                if (chunk == null) {
                    continue;
                }

                int maximumLocalY = slot == maximumSlot ? maximumY & (VoxelChunk.Size - 1) : VoxelChunk.Size - 1;
                int localY = chunk.FindTopmostBlockAtIndex(columnStart, maximumLocalY);
                if (localY >= 0) {
                    worldY = (chunk.Coordinates.Y << VoxelChunk.SizeBits) + localY;
                    return true;
                }
            }

            worldY = default;
            return false;
        }

        // 调用方在覆盖或移除区块前须停止对旧区块的写入。
        public void SetChunk(int chunkY, VoxelChunk chunk) {
            if (chunk != null && chunk.Coordinates != new Point3(m_coordinates.X, chunkY, m_coordinates.Y)) {
                throw new ArgumentException("体素区块坐标与槽位不匹配。", nameof(chunk));
            }
            Volatile.Write(ref m_chunks[chunkY - m_firstChunkY], chunk);
        }

        public bool TrySetUniformAirLight(int chunkY, int light) {
            ref VoxelChunk slot = ref m_chunks[chunkY - m_firstChunkY];
            VoxelChunk chunk = Volatile.Read(ref slot);
            VoxelValue litAir = new(0, light);
            if (chunk != null) {
                return chunk.TryGetUniformValue(out VoxelValue current)
                    && current.BlockId == 0 && current.Data == 0
                    && chunk.TryReplaceUniform(current, litAir);
            }
            if (litAir == default) {
                return true;
            }
            VoxelChunk created = new(new Point3(m_coordinates.X, chunkY, m_coordinates.Y), litAir);
            return Interlocked.CompareExchange(ref slot, created, null) == null;
        }

        public void Clear() => Array.Clear(m_chunks);
    }
}
