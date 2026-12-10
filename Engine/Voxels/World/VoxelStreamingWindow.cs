namespace Engine.Voxels.World {
    public readonly record struct VoxelStreamingWindow {
        public VoxelStreamingWindow(Vector3 center, float horizontalRadius, float verticalRadius) {
            if (!float.IsFinite(center.X) || !float.IsFinite(center.Y) || !float.IsFinite(center.Z)) {
                throw new ArgumentOutOfRangeException(nameof(center));
            }
            ValidateRadius(horizontalRadius, nameof(horizontalRadius));
            ValidateRadius(verticalRadius, nameof(verticalRadius));
            Center = center;
            HorizontalRadius = horizontalRadius;
            VerticalRadius = verticalRadius;
        }

        public Vector3 Center { get; }

        public float HorizontalRadius { get; }

        public float VerticalRadius { get; }

        public static void GetColumnBounds(Vector2 center, float radius, out Point2 min, out Point2 max) {
            if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) {
                throw new ArgumentOutOfRangeException(nameof(center));
            }
            ValidateRadius(radius, nameof(radius));
            // 先扩展精度再加减半径，避免远离原点时把较小的加载窗口舍入到同一列。
            min = new(GetChunkCoordinate((double)center.X - radius), GetChunkCoordinate((double)center.Y - radius));
            max = new(GetChunkCoordinate((double)center.X + radius), GetChunkCoordinate((double)center.Y + radius));
        }

        public static bool ContainsColumn(Vector2 center, Point2 column, float radius) =>
            GetSquaredColumnDistance(center, column) <= (double)radius * radius;

        public static double GetSquaredColumnDistance(Vector2 center, Point2 column) =>
            GetSquaredColumnDistance(center, column.X, column.Y);

        public static ColumnEnumerator EnumerateColumns(Vector2 center, float radius) =>
            new(center, radius, includeAnchor: false);

        public ChunkEnumerator EnumerateChunks(VoxelWorldHeight height, bool includeContainingColumn = true) {
            GetVerticalBounds(height, out int first, out int last);
            return new ChunkEnumerator(new ColumnEnumerator(Center.XZ, HorizontalRadius, includeContainingColumn), first, last);
        }

        public bool Contains(Point3 chunk) => chunk.Y >= GetChunkCoordinate((double)Center.Y - VerticalRadius)
            && chunk.Y <= GetChunkCoordinate((double)Center.Y + VerticalRadius)
            && ContainsHorizontalChunk(chunk.X, chunk.Z);

        internal bool ContainsHorizontalChunk(int chunkX, int chunkZ) =>
            (chunkX == GetChunkCoordinate(Center.X) && chunkZ == GetChunkCoordinate(Center.Z))
            || GetSquaredColumnDistance(Center.XZ, chunkX, chunkZ) <= (double)HorizontalRadius * HorizontalRadius;

        public void GetVerticalBounds(VoxelWorldHeight height, out int min, out int max) {
            min = Math.Max(height.FirstChunkY, GetChunkCoordinate((double)Center.Y - VerticalRadius));
            max = Math.Min(height.LastChunkY, GetChunkCoordinate((double)Center.Y + VerticalRadius));
        }

        public struct ColumnEnumerator {
            readonly Point2 m_min;
            readonly Point2 m_max;
            readonly Point2 m_anchor;
            readonly bool m_includeAnchor;
            readonly Vector2 m_center;
            readonly double m_radiusSquared;
            Point2 m_next;

            internal ColumnEnumerator(Vector2 center, float radius, bool includeAnchor) {
                GetColumnBounds(center, radius, out m_min, out m_max);
                m_next = m_min;
                m_anchor = new Point2(GetChunkCoordinate(center.X), GetChunkCoordinate(center.Y));
                m_includeAnchor = includeAnchor;
                m_center = center;
                m_radiusSquared = (double)radius * radius;
            }

            public Point2 Current { get; private set; }

            public readonly ColumnEnumerator GetEnumerator() => this;

            public bool MoveNext() {
                while (m_next.X <= m_max.X) {
                    Point2 candidate = m_next;
                    if (candidate.Y == m_max.Y) {
                        m_next = new Point2(candidate.X + 1, m_min.Y);
                    }
                    else {
                        m_next.Y++;
                    }

                    if ((m_includeAnchor && candidate == m_anchor)
                        || GetSquaredColumnDistance(m_center, candidate.X, candidate.Y) <= m_radiusSquared) {
                        Current = candidate;
                        return true;
                    }
                }
                return false;
            }
        }

        public struct ChunkEnumerator {
            ColumnEnumerator m_columns;
            readonly int m_firstSection;
            readonly int m_lastSection;
            int m_nextSection;
            bool m_hasColumn;

            internal ChunkEnumerator(ColumnEnumerator columns, int firstSection, int lastSection) {
                m_columns = columns;
                m_firstSection = firstSection;
                m_lastSection = lastSection;
            }

            public Point3 Current { get; private set; }

            public readonly ChunkEnumerator GetEnumerator() => this;

            public bool MoveNext() {
                if (m_firstSection > m_lastSection) {
                    return false;
                }
                if (!m_hasColumn || m_nextSection > m_lastSection) {
                    if (!m_columns.MoveNext()) {
                        return false;
                    }
                    m_hasColumn = true;
                    m_nextSection = m_firstSection;
                }
                Point2 column = m_columns.Current;
                Current = new Point3(column.X, m_nextSection++, column.Y);
                return true;
            }
        }

        static double GetSquaredColumnDistance(Vector2 center, int chunkX, int chunkZ) {
            double x = center.X - (chunkX + 0.5) * VoxelChunk.Size;
            double z = center.Y - (chunkZ + 0.5) * VoxelChunk.Size;
            return x * x + z * z;
        }

        static int GetChunkCoordinate(double position) =>
            (int)Math.Clamp(Math.Floor(position), int.MinValue, int.MaxValue) >> VoxelChunk.SizeBits;

        static void ValidateRadius(float radius, string name) {
            if (!float.IsFinite(radius) || radius < 0) {
                throw new ArgumentOutOfRangeException(name);
            }
        }
    }
}
