#nullable enable

namespace Engine.Voxels.World {
    // 返回 false 时可在后续更新重试。返回 true 且分段为空表示已加载的全空气分段。
    // 异步请求由宿主追踪。在窗口外取消任务和丢弃过期结果也由宿主负责。
    public delegate bool VoxelChunkLoader(Point3 coordinates, out VoxelChunk? chunk);

    // 由世界更新线程管理区块和方块的访问。
    public sealed class VoxelWorld {
        // 空引用表示已加载的全空气区块。缺少键表示区块未加载。
        readonly VoxelChunkIndex m_chunks = new();
        // 释放列表只在一次流送更新期间使用，复用它避免区块窗口移动时反复分配。
        readonly List<(Point3 Coordinates, VoxelChunk? Chunk)> m_releaseBuffer = [];
        HashSet<Point3>? m_pendingLoads;
        bool m_streaming;

        public VoxelWorld(VoxelWorldHeight height) => Height = height;

        public VoxelWorldHeight Height { get; }

        public bool TryAddChunk(VoxelChunk chunk) {
            ArgumentNullException.ThrowIfNull(chunk);
            EnsureNotStreaming();
            Point3 coordinates = chunk.Coordinates;
            return coordinates.X is >= VoxelChunk.MinimumChunkCoordinate and <= VoxelChunk.MaximumChunkCoordinate
                && coordinates.Z is >= VoxelChunk.MinimumChunkCoordinate and <= VoxelChunk.MaximumChunkCoordinate
                && Height.IntersectsChunk(coordinates.Y)
                && m_chunks.TryAdd(coordinates, chunk);
        }

        public bool TryGetChunk(Point3 coordinates, out VoxelChunk? chunk) =>
            m_chunks.TryGet(coordinates, out chunk);

        // 已加载的全空气区块也满足驻留要求。世界高度之外没有需要等待的区块。
        public bool AreChunksLoaded(Point3 minCell, Point3 maxCell) {
            if (!Height.TryGetChunkBounds(minCell, maxCell, out Point3 minChunk, out Point3 maxChunk)) {
                return true;
            }

            for (int x = minChunk.X; x <= maxChunk.X; x++) {
                for (int z = minChunk.Z; z <= maxChunk.Z; z++) {
                    for (int y = minChunk.Y; y <= maxChunk.Y; y++) {
                        if (!m_chunks.Contains(new Point3(x, y, z))) {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        public bool TryRemoveChunk(Point3 coordinates, out VoxelChunk? chunk) {
            EnsureNotStreaming();
            return m_chunks.TryRemove(coordinates, out chunk);
        }

        // 加载和释放回调只能读世界。若保存失败，由异常中止卸载并保留区块。
        public void UpdateStreaming(ReadOnlySpan<VoxelStreamingWindow> windows, VoxelChunkLoader load,
            Action<Point3, VoxelChunk?> release) {
            ArgumentNullException.ThrowIfNull(load);
            ArgumentNullException.ThrowIfNull(release);
            EnsureNotStreaming();
            m_streaming = true;
            HashSet<Point3>? pendingLoads = windows.Length > 1 ? m_pendingLoads : null;

            try {
                m_releaseBuffer.Clear();
                foreach ((Point3 coordinates, VoxelChunk? chunk) in m_chunks) {
                    if (!IsRequested(coordinates, windows)) {
                        m_releaseBuffer.Add((coordinates, chunk));
                    }
                }
                foreach ((Point3 coordinates, VoxelChunk? chunk) in m_releaseBuffer) {
                    release(coordinates, chunk);
                    m_chunks.TryRemove(coordinates, out _);
                }

                foreach (VoxelStreamingWindow window in windows) {
                    foreach (Point3 coordinates in window.EnumerateChunks(Height)) {
                        if (m_chunks.Contains(coordinates) || pendingLoads?.Contains(coordinates) == true) {
                            continue;
                        }
                        if (!load(coordinates, out VoxelChunk? chunk)) {
                            if (windows.Length > 1) {
                                pendingLoads ??= m_pendingLoads = [];
                                pendingLoads.Add(coordinates);
                            }
                            continue;
                        }
                        if (chunk != null && chunk.Coordinates != coordinates) {
                            throw new InvalidOperationException("加载器必须返回指定坐标的体素区块。");
                        }
                        if (!m_chunks.TryAdd(coordinates, chunk)) {
                            throw new InvalidOperationException("加载器返回了已经登记的体素区块。");
                        }
                    }
                }
            }
            finally {
                m_releaseBuffer.Clear();
                pendingLoads?.Clear();
                m_streaming = false;
            }
        }

        void EnsureNotStreaming() {
            if (m_streaming) {
                throw new InvalidOperationException("加载或释放区块时不能修改体素世界。");
            }
        }

        static bool IsRequested(Point3 coordinates, ReadOnlySpan<VoxelStreamingWindow> windows) {
            foreach (VoxelStreamingWindow window in windows) {
                if (window.Contains(coordinates)) {
                    return true;
                }
            }
            return false;
        }

        // 已加载区块中的空气也算读取成功。
        public bool TryGetCell(Point3 position, out VoxelValue value) {
            value = default;
            if (!Height.ContainsCell(position.Y) || !TryGetChunk(VoxelChunk.GetChunkCoordinates(position), out VoxelChunk? chunk)) {
                return false;
            }
            if (chunk != null) {
                Point3 local = VoxelChunk.GetLocalCoordinates(position);
                value = chunk.GetCell(local.X, local.Y, local.Z);
            }
            return true;
        }

        public bool TrySetCell(Point3 position, VoxelValue value) {
            EnsureNotStreaming();
            if (!Height.ContainsCell(position.Y)) {
                return false;
            }
            Point3 coordinates = VoxelChunk.GetChunkCoordinates(position);
            if (!TryGetChunk(coordinates, out VoxelChunk? chunk)) {
                return false;
            }
            Point3 local = VoxelChunk.GetLocalCoordinates(position);
            if (chunk != null) {
                chunk.SetCell(local.X, local.Y, local.Z, value);
            }
            else if (value != default) {
                VoxelChunk materialized = new(coordinates);
                materialized.SetCell(local.X, local.Y, local.Z, value);
                if (!m_chunks.TrySet(coordinates, materialized)) {
                    throw new InvalidOperationException("全空气区块在写入时已被移除。");
                }
            }
            return true;
        }
    }
}
