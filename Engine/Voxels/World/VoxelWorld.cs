#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace Engine.Voxels {
    // 返回 false 时可在后续更新重试。返回 true 且分段为空表示已加载的全空气分段。
    // 异步请求由宿主追踪。在窗口外取消任务和丢弃过期结果也由宿主负责。
    public delegate bool VoxelChunkLoader(Point3 coordinates, out VoxelChunk? chunk);

    // 由世界更新线程管理区块和方块的访问。
    public sealed class VoxelWorld {
        readonly Dictionary<Point3, VoxelChunk> m_chunks = [];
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

        public bool TryGetChunk(Point3 coordinates, [NotNullWhen(true)] out VoxelChunk? chunk) =>
            m_chunks.TryGetValue(coordinates, out chunk);

        // 已加载的全空气区块也满足驻留要求。世界高度之外没有需要等待的区块。
        public bool AreChunksLoaded(Point3 minCell, Point3 maxCell) {
            if (!Height.TryGetChunkBounds(minCell, maxCell, out Point3 minChunk, out Point3 maxChunk)) {
                return true;
            }

            for (int x = minChunk.X; x <= maxChunk.X; x++) {
                for (int z = minChunk.Z; z <= maxChunk.Z; z++) {
                    for (int y = minChunk.Y; y <= maxChunk.Y; y++) {
                        if (!m_chunks.ContainsKey(new Point3(x, y, z))) {
                            return false;
                        }
                    }
                }
            }
            return true;
        }

        public bool TryRemoveChunk(Point3 coordinates, [NotNullWhen(true)] out VoxelChunk? chunk) {
            EnsureNotStreaming();
            return m_chunks.Remove(coordinates, out chunk);
        }

        // 加载和释放回调只能读世界。若保存失败，由异常中止卸载并保留区块。
        public void UpdateStreaming(ReadOnlySpan<VoxelStreamingWindow> windows, VoxelChunkLoader load,
            Action<VoxelChunk> release) {
            ArgumentNullException.ThrowIfNull(load);
            ArgumentNullException.ThrowIfNull(release);
            EnsureNotStreaming();
            m_streaming = true;
            HashSet<Point3>? pendingLoads = windows.Length > 1 ? m_pendingLoads : null;

            try {
                foreach (VoxelChunk chunk in m_chunks.Values) {
                    if (!IsRequested(chunk.Coordinates, windows)) {
                        release(chunk);
                        m_chunks.Remove(chunk.Coordinates);
                    }
                }

                foreach (VoxelStreamingWindow window in windows) {
                    foreach (Point3 coordinates in window.EnumerateChunks(Height)) {
                        if (m_chunks.ContainsKey(coordinates) || pendingLoads?.Contains(coordinates) == true) {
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
                        m_chunks.Add(coordinates, chunk ?? new VoxelChunk(coordinates));
                    }
                }
            }
            finally {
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
            if (Height.ContainsCell(position.Y) && TryGetChunk(VoxelChunk.GetChunkCoordinates(position), out VoxelChunk? chunk)) {
                Point3 local = VoxelChunk.GetLocalCoordinates(position);
                value = chunk.GetCell(local.X, local.Y, local.Z);
                return true;
            }

            value = default;
            return false;
        }

        public bool TrySetCell(Point3 position, VoxelValue value) {
            EnsureNotStreaming();
            if (!Height.ContainsCell(position.Y) || !TryGetChunk(VoxelChunk.GetChunkCoordinates(position), out VoxelChunk? chunk)) {
                return false;
            }

            Point3 local = VoxelChunk.GetLocalCoordinates(position);
            chunk.SetCell(local.X, local.Y, local.Z, value);
            return true;
        }
    }
}
