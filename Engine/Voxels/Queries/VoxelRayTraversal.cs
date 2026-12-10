namespace Engine.Voxels.Queries {
    // 按网格穿越顺序枚举有限线段上的单元格。边或角上的平局依次处理 X、Y、Z。
    public struct VoxelRayTraversal {
        const float ExclusiveUpperCoordinate = 2147483648f;

        Axis m_x;
        Axis m_y;
        Axis m_z;
        bool m_active;
        bool m_started;
        double m_entryFraction;

        public VoxelRayTraversal(Vector3 start, Vector3 end, float maximumDistance = float.PositiveInfinity) {
            if (!(maximumDistance >= 0f)) {
                throw new ArgumentOutOfRangeException(nameof(maximumDistance));
            }
            if (!IsInGrid(start) || !IsInGrid(end)) {
                return;
            }

            Vector3 displacement = end - start;
            float fullLength = displacement.Length();
            Vector3 direction = fullLength > 0f ? displacement / fullLength : Vector3.UnitX;
            Ray = new Ray3(start, direction);
            Length = MathF.Min(fullLength, maximumDistance);

            // 截断终点保留双精度。坐标较大时，单精度的相邻值可能跨越多个格子。
            double fraction = fullLength > Length ? (double)Length / fullLength : 1d;
            m_x = new Axis(start.X, start.X + ((double)end.X - start.X) * fraction);
            m_y = new Axis(start.Y, start.Y + ((double)end.Y - start.Y) * fraction);
            m_z = new Axis(start.Z, start.Z + ((double)end.Z - start.Z) * fraction);
            m_active = true;
        }

        public Ray3 Ray { get; }
        public float Length { get; }
        public Point3 Cell => new(m_x.Cell, m_y.Cell, m_z.Cell);
        public float EntryDistance => (float)(m_entryFraction * Length);
        public float ExitDistance => (float)(Math.Min(1d, Math.Min(m_x.Next, Math.Min(m_y.Next, m_z.Next))) * Length);

        public bool MoveNext() {
            if (!m_active) {
                return false;
            }
            if (!m_started) {
                m_started = true;
                return true;
            }

            double next = Math.Min(m_x.Next, Math.Min(m_y.Next, m_z.Next));
            if (double.IsPositiveInfinity(next)) {
                m_active = false;
                return false;
            }

            m_entryFraction = next;
            if (next == m_x.Next) {
                m_x.Advance();
            }
            else if (next == m_y.Next) {
                m_y.Advance();
            }
            else {
                m_z.Advance();
            }
            return true;
        }

        static bool IsInGrid(Vector3 point) =>
            point.X >= int.MinValue && point.X < ExclusiveUpperCoordinate
            && point.Y >= int.MinValue && point.Y < ExclusiveUpperCoordinate
            && point.Z >= int.MinValue && point.Z < ExclusiveUpperCoordinate;

        struct Axis {
            readonly int m_end;
            readonly int m_step;
            readonly double m_interval;

            public Axis(float start, double end) {
                Cell = (int)MathF.Floor(start);
                m_end = (int)Math.Floor(end);
                if (Cell == m_end) {
                    Next = double.PositiveInfinity;
                    return;
                }

                m_step = Cell < m_end ? 1 : -1;
                m_interval = 1d / Math.Abs(end - start);
                Next = m_step > 0 ? (Cell + 1d - start) * m_interval : (start - (double)Cell) * m_interval;
            }

            public int Cell { get; private set; }
            public double Next { get; private set; }

            public void Advance() {
                Cell += m_step;
                Next = Cell == m_end ? double.PositiveInfinity : Next + m_interval;
            }
        }
    }
}
