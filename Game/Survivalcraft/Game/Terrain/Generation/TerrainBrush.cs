using Engine;

namespace Game {
    public class TerrainBrush {
        public struct Cell : IComparable<Cell> {
            public short X;

            public short Y;

            public short Z;

            public long Value;

            public int CompareTo(Cell other) => PackKey(X, Y, Z).CompareTo(PackKey(other.X, other.Y, other.Z));
        }

        public class Brush {
            public long m_value;

            public Func<long?, long?> m_handler1;

            public Func<Point3, long?> m_handler2;

            public static implicit operator Brush(long value) => new() { m_value = value };

            public static implicit operator Brush(Func<long?, long?> handler) => new() { m_handler1 = handler };

            public static implicit operator Brush(Func<Point3, long?> handler) => new() { m_handler2 = handler };

            public long? Paint(TerrainBrush terrainBrush, Point3 p) {
                if (m_handler1 != null) {
                    return m_handler1(terrainBrush.GetValue(p.X, p.Y, p.Z));
                }
                if (m_handler2 != null) {
                    return m_handler2(p);
                }
                return m_value;
            }
        }

        public class Counter {
            public long m_value;

            public Func<long?, int> m_handler1;

            public Func<Point3, int> m_handler2;

            public static implicit operator Counter(long value) => new() { m_value = value };

            public static implicit operator Counter(Func<long?, int> handler) => new() { m_handler1 = handler };

            public static implicit operator Counter(Func<Point3, int> handler) => new() { m_handler2 = handler };

            public int Count(TerrainBrush terrainBrush, Point3 p) {
                if (m_handler1 != null) {
                    return m_handler1(terrainBrush.GetValue(p));
                }
                if (m_handler2 != null) {
                    return m_handler2(p);
                }
                if (terrainBrush.GetValue(p) != m_value) {
                    return 0;
                }
                return 1;
            }
        }

        readonly record struct BrushKey(long Value) {
            // 乘法混合 Z，避免规则体积中 Y 与 Z 的低位异或产生碰撞。
            public override int GetHashCode() => unchecked((int)((uint)Value + (uint)(Value >> 32) * 0x9E3779B9u));
        }

        Dictionary<BrushKey, Cell> m_cellsDictionary = [];

        Cell[] m_cells;
        Point3 m_minimumCell;
        Point3 m_maximumCell;

        public ReadOnlySpan<Cell> Cells => m_cells;

        public static long Key(int x, int y, int z) {
            ValidateCoordinates(x, y, z);
            return PackKey(x, y, z);
        }

        static long PackKey(int x, int y, int z) =>
            ((long)(z - short.MinValue) << 32) | ((long)(x - short.MinValue) << 16) | (uint)(y - short.MinValue);

        static bool IsCoordinateValid(int coordinate) => coordinate is >= short.MinValue and <= short.MaxValue;

        static void ValidateCoordinates(int x, int y, int z) {
            if (!IsCoordinateValid(x)) {
                throw new ArgumentOutOfRangeException(nameof(x), x, "刷子坐标必须在 Int16 范围内。");
            }
            if (!IsCoordinateValid(y)) {
                throw new ArgumentOutOfRangeException(nameof(y), y, "刷子坐标必须在 Int16 范围内。");
            }
            if (!IsCoordinateValid(z)) {
                throw new ArgumentOutOfRangeException(nameof(z), z, "刷子坐标必须在 Int16 范围内。");
            }
        }

        Dictionary<BrushKey, Cell> EditableCells => m_cellsDictionary ?? throw new InvalidOperationException("已编译的刷子不能修改。");

        public void Compile() {
            if (m_cellsDictionary == null) {
                return;
            }
            Cell[] compiled = new Cell[m_cellsDictionary.Count];
            m_cellsDictionary.Values.CopyTo(compiled, 0);
            CalculateBounds(out m_minimumCell, out m_maximumCell);
            Array.Sort(compiled);
            m_cells = compiled;
            m_cellsDictionary = null;
        }

        public int CountNonDiagonalNeighbors(int x, int y, int z, Counter counter) => 0
            + counter.Count(this, new Point3(x - 1, y, z))
            + counter.Count(this, new Point3(x + 1, y, z))
            + counter.Count(this, new Point3(x, y - 1, z))
            + counter.Count(this, new Point3(x, y + 1, z))
            + counter.Count(this, new Point3(x, y, z - 1))
            + counter.Count(this, new Point3(x, y, z + 1));

        public int CountBox(int x,
            int y,
            int z,
            int sizeX,
            int sizeY,
            int sizeZ,
            Counter counter) {
            int num = 0;
            long endX = Math.Min((long)x + sizeX, (long)int.MaxValue + 1);
            long endY = Math.Min((long)y + sizeY, (long)int.MaxValue + 1);
            long endZ = Math.Min((long)z + sizeZ, (long)int.MaxValue + 1);
            for (long i = x; i < endX; i++) {
                for (long j = y; j < endY; j++) {
                    for (long k = z; k < endZ; k++) {
                        num += counter.Count(this, new Point3((int)i, (int)j, (int)k));
                    }
                }
            }
            return num;
        }

        public void Replace(long oldValue, long newValue) {
            Dictionary<BrushKey, Cell> cells = EditableCells;
            Dictionary<BrushKey, Cell> dictionary = new(cells.Count);
            foreach (KeyValuePair<BrushKey, Cell> item in cells) {
                Cell value = item.Value;
                if (value.Value == oldValue) {
                    value.Value = newValue;
                }
                dictionary[item.Key] = value;
            }
            m_cellsDictionary = dictionary;
        }

        public void CalculateBounds(out Point3 min, out Point3 max) {
            if (m_cellsDictionary == null) {
                min = m_minimumCell;
                max = m_maximumCell;
                return;
            }
            min = Point3.Zero;
            max = Point3.Zero;
            bool flag = true;
            foreach (Cell value in m_cellsDictionary.Values) {
                if (flag) {
                    flag = false;
                    min.X = max.X = value.X;
                    min.Y = max.Y = value.Y;
                    min.Z = max.Z = value.Z;
                }
                else {
                    min.X = MathUtils.Min(min.X, value.X);
                    min.Y = MathUtils.Min(min.Y, value.Y);
                    min.Z = MathUtils.Min(min.Z, value.Z);
                    max.X = MathUtils.Max(max.X, value.X);
                    max.Y = MathUtils.Max(max.Y, value.Y);
                    max.Z = MathUtils.Max(max.Z, value.Z);
                }
            }
        }

        public long? GetValue(Point3 p) => GetValue(p.X, p.Y, p.Z);

        public long? GetValue(int x, int y, int z) {
            if (!IsCoordinateValid(x) || !IsCoordinateValid(y) || !IsCoordinateValid(z)) {
                return null;
            }
            long key = PackKey(x, y, z);
            if (m_cellsDictionary != null) {
                return m_cellsDictionary.TryGetValue(new BrushKey(key), out Cell value) ? value.Value : null;
            }

            int low = 0;
            int high = m_cells.Length - 1;
            while (low <= high) {
                int middle = low + (high - low) / 2;
                ref readonly Cell cell = ref m_cells[middle];
                long cellKey = PackKey(cell.X, cell.Y, cell.Z);
                if (cellKey == key) {
                    return cell.Value;
                }
                if (cellKey < key) {
                    low = middle + 1;
                }
                else {
                    high = middle - 1;
                }
            }
            return null;
        }

        public void AddCell(int x, int y, int z, Brush brush) {
            ValidateCoordinates(x, y, z);
            _ = EditableCells;
            AddBrushedCell(x, y, z, brush);
        }

        public void AddCell(int x, int y, int z, long value) {
            ValidateCoordinates(x, y, z);
            SetCell(x, y, z, value);
        }

        void SetCell(int x, int y, int z, long value) =>
            EditableCells[new BrushKey(PackKey(x, y, z))] = new Cell { X = (short)x, Y = (short)y, Z = (short)z, Value = value };

        void AddBrushedCell(int x, int y, int z, Brush brush) {
            if (brush.Paint(this, new Point3(x, y, z)) is long value) {
                SetCell(x, y, z, value);
            }
        }

        public void AddBox(int x,
            int y,
            int z,
            int sizeX,
            int sizeY,
            int sizeZ,
            Brush brush) {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0) {
                return;
            }
            _ = EditableCells;
            ValidateCoordinates(x, y, z);
            int endX = GetBoxEnd(x, sizeX, nameof(sizeX));
            int endY = GetBoxEnd(y, sizeY, nameof(sizeY));
            int endZ = GetBoxEnd(z, sizeZ, nameof(sizeZ));
            AddBoxCells(x, y, z, endX, endY, endZ, brush);
        }

        static int GetBoxEnd(int origin, int size, string parameterName) {
            long end = (long)origin + size;
            if (end > short.MaxValue + 1) {
                throw new ArgumentOutOfRangeException(parameterName, size, "刷子的末端坐标超出 Int16 范围。");
            }
            return (int)end;
        }

        void AddBoxCells(int x, int y, int z, int endX, int endY, int endZ, Brush brush) {
            for (int i = x; i < endX; i++) {
                for (int j = y; j < endY; j++) {
                    for (int k = z; k < endZ; k++) {
                        AddBrushedCell(i, j, k, brush);
                    }
                }
            }
        }

        public void AddRay(int x1,
            int y1,
            int z1,
            int x2,
            int y2,
            int z2,
            int sizeX,
            int sizeY,
            int sizeZ,
            Brush brush) {
            if (sizeX <= 0 || sizeY <= 0 || sizeZ <= 0) {
                return;
            }
            _ = EditableCells;
            ValidateCoordinates(x1, y1, z1);
            ValidateCoordinates(x2, y2, z2);
            int minX = Math.Min(x1, x2);
            int minY = Math.Min(y1, y2);
            int minZ = Math.Min(z1, z2);
            int maxX = Math.Max(x1, x2);
            int maxY = Math.Max(y1, y2);
            int maxZ = Math.Max(z1, z2);
            GetBoxEnd(maxX, sizeX, nameof(sizeX));
            GetBoxEnd(maxY, sizeY, nameof(sizeY));
            GetBoxEnd(maxZ, sizeZ, nameof(sizeZ));
            Vector3 vector = new Vector3(x1, y1, z1) + new Vector3(0.5f);
            Vector3 vector2 = new Vector3(x2, y2, z2) + new Vector3(0.5f);
            Vector3 vector3 = 0.33f * Vector3.Normalize(vector2 - vector);
            int num = (int)MathF.Round(3f * Vector3.Distance(vector, vector2));
            Vector3 vector4 = vector;
            for (int i = 0; i < num; i++) {
                // 长射线累积舍入时仍限定在已校验的采样范围内。
                int x3 = Math.Clamp(Terrain.ToCell(vector4.X), minX, maxX);
                int y3 = Math.Clamp(Terrain.ToCell(vector4.Y), minY, maxY);
                int z3 = Math.Clamp(Terrain.ToCell(vector4.Z), minZ, maxZ);
                AddBoxCells(x3, y3, z3, x3 + sizeX, y3 + sizeY, z3 + sizeZ, brush);
                vector4 += vector3;
            }
        }

        public void PaintFastSelective(TerrainColumn chunk, int x, int y, int z, long onlyInValue) =>
            PaintFastSelective(chunk, x, y, z, onlyInValue, 0, TerrainColumn.Height);

        internal void PaintFastSelective(TerrainColumn chunk, int x, int y, int z, long onlyInValue, int minY, int maxY) {
            if (!OverlapsColumn(chunk.Origin, x, y, z, minY, maxY)) {
                return;
            }
            x -= chunk.Origin.X;
            z -= chunk.Origin.Y;
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= 0
                    && num < TerrainColumn.Size
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= 0
                    && num3 < TerrainColumn.Size) {
                    int index = TerrainColumn.CalculateCellIndex(num, num2, num3);
                    long cellValueFast = chunk.GetCellValueFast(index);
                    if (onlyInValue == cellValueFast) {
                        chunk.SetCellValueFast(index, cell.Value);
                    }
                }
            }
        }

        public void PaintFastSelective(Terrain terrain,
            int x,
            int y,
            int z,
            int minX,
            int maxX,
            int minY,
            int maxY,
            int minZ,
            int maxZ,
            long onlyInValue) {
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                long num = (long)x + cell.X;
                long num2 = (long)y + cell.Y;
                long num3 = (long)z + cell.Z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ) {
                    long cellValueFast = terrain.GetCellValueFast((int)num, (int)num2, (int)num3);
                    if (onlyInValue == cellValueFast) {
                        terrain.SetCellValueFast((int)num, (int)num2, (int)num3, cell.Value);
                    }
                }
            }
        }

        public void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z) =>
            PaintFastAvoidWater(chunk, x, y, z, BuiltInBlocks.Water);

        internal void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z, int waterContents) =>
            PaintFastAvoidWater(chunk, x, y, z, waterContents, 0, TerrainColumn.Height);

        internal void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z, int waterContents, int minY, int maxY) {
            CaveWaterBoundary boundary = default;
            PaintFastAvoidWater(chunk, x, y, z, waterContents, minY, maxY, ref boundary);
        }

        internal void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z, int waterContents, int minY, int maxY,
            scoped ref CaveWaterBoundary boundary) {
            if (!OverlapsColumn(chunk.Origin, x, y, z, minY, maxY)) {
                return;
            }
            x -= chunk.Origin.X;
            z -= chunk.Origin.Y;
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= 0
                    && num < TerrainColumn.Size
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= 0
                    && num3 < TerrainColumn.Size) {
                    if (chunk.GetCellContentsFast(num, num2, num3) != waterContents
                        && !boundary.ContainsWater(chunk, num - 1, num2, num3, waterContents)
                        && !boundary.ContainsWater(chunk, num + 1, num2, num3, waterContents)
                        && !boundary.ContainsWater(chunk, num, num2, num3 - 1, waterContents)
                        && !boundary.ContainsWater(chunk, num, num2, num3 + 1, waterContents)
                        && (num2 == TerrainColumn.HeightMinusOne || chunk.GetCellContentsFast(num, num2 + 1, num3) != waterContents)) {
                        chunk.SetCellValueFast(num, num2, num3, cell.Value);
                    }
                }
            }
        }

        public void PaintFastAvoidWater(Terrain terrain,
            int x,
            int y,
            int z,
            int minX,
            int maxX,
            int minY,
            int maxY,
            int minZ,
            int maxZ) {
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                long num = (long)x + cell.X;
                long num2 = (long)y + cell.Y;
                long num3 = (long)z + cell.Z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ
                    && terrain.GetCellContentsFast((int)num, (int)num2, (int)num3) != BuiltInBlocks.Water
                    && GetNeighborContents(terrain, num - 1, num2, num3) != BuiltInBlocks.Water
                    && GetNeighborContents(terrain, num + 1, num2, num3) != BuiltInBlocks.Water
                    && GetNeighborContents(terrain, num, num2, num3 - 1) != BuiltInBlocks.Water
                    && GetNeighborContents(terrain, num, num2, num3 + 1) != BuiltInBlocks.Water
                    && GetNeighborContents(terrain, num, num2 + 1, num3) != BuiltInBlocks.Water) {
                    terrain.SetCellValueFast((int)num, (int)num2, (int)num3, cell.Value);
                }
            }
        }

        static bool IsWorldCoordinateValid(long coordinate) => coordinate is >= int.MinValue and <= int.MaxValue;

        static int GetNeighborContents(Terrain terrain, long x, long y, long z) =>
            IsWorldCoordinateValid(x) && IsWorldCoordinateValid(y) && IsWorldCoordinateValid(z)
                ? terrain.GetCellContents((int)x, (int)y, (int)z)
                : BuiltInBlocks.Air;

        public void PaintFast(TerrainColumn chunk, int x, int y, int z) =>
            PaintFast(chunk, x, y, z, 0, TerrainColumn.Height);

        internal void PaintFast(TerrainColumn chunk, int x, int y, int z, int minY, int maxY) {
            if (!OverlapsColumn(chunk.Origin, x, y, z, minY, maxY)) {
                return;
            }
            x -= chunk.Origin.X;
            z -= chunk.Origin.Y;
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= 0
                    && num < TerrainColumn.Size
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= 0
                    && num3 < TerrainColumn.Size) {
                    chunk.SetCellValueFast(num, num2, num3, cell.Value);
                }
            }
        }

        public void PaintFast(Terrain terrain,
            int x,
            int y,
            int z,
            int minX,
            int maxX,
            int minY,
            int maxY,
            int minZ,
            int maxZ) {
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                long num = (long)x + cell.X;
                long num2 = (long)y + cell.Y;
                long num3 = (long)z + cell.Z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ) {
                    terrain.SetCellValueFast((int)num, (int)num2, (int)num3, cell.Value);
                }
            }
        }

        public void Paint(SubsystemTerrain terrain, int x, int y, int z) {
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                long worldX = (long)x + cell.X;
                long worldY = (long)y + cell.Y;
                long worldZ = (long)z + cell.Z;
                if (IsWorldCoordinateValid(worldX) && IsWorldCoordinateValid(worldY) && IsWorldCoordinateValid(worldZ)) {
                    terrain.ChangeCell((int)worldX, (int)worldY, (int)worldZ, cell.Value);
                }
            }
        }

        bool OverlapsColumn(Point2 columnOrigin, int x, int y, int z, int minY, int maxY) {
            long localX = (long)x - columnOrigin.X;
            long localZ = (long)z - columnOrigin.Y;
            return !Cells.IsEmpty
                && localX + m_maximumCell.X >= 0 && localX + m_minimumCell.X < TerrainColumn.Size
                && localZ + m_maximumCell.Z >= 0 && localZ + m_minimumCell.Z < TerrainColumn.Size
                && (long)y + m_maximumCell.Y >= minY && (long)y + m_minimumCell.Y < maxY;
        }
    }
}
