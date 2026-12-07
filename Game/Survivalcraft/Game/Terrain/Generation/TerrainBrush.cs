using Engine;

namespace Game {
    public class TerrainBrush {
        public struct Cell : IComparable<Cell> {
            public sbyte X;

            public sbyte Y;

            public sbyte Z;

            public long Value;

            public int CompareTo(Cell other) => Key(X, Y, Z) - Key(other.X, other.Y, other.Z);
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

        Dictionary<int, Cell> m_cellsDictionary = [];

        Cell[] m_cells;
        Point3 m_minimumCell;
        Point3 m_maximumCell;

        public ReadOnlySpan<Cell> Cells => m_cells;

        public static int Key(int x, int y, int z) => y + 128 + ((x + 128) << 8) + ((z + 128) << 16);

        public void Compile() {
            m_cells = new Cell[m_cellsDictionary.Values.Count];
            m_minimumCell = new Point3(int.MaxValue);
            m_maximumCell = new Point3(int.MinValue);
            int num = 0;
            foreach (Cell value in m_cellsDictionary.Values) {
                m_cells[num++] = value;
                Point3 position = new(value.X, value.Y, value.Z);
                m_minimumCell = Point3.Min(m_minimumCell, position);
                m_maximumCell = Point3.Max(m_maximumCell, position);
            }
            Array.Sort(m_cells);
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
            for (int i = x; i < x + sizeX; i++) {
                for (int j = y; j < y + sizeY; j++) {
                    for (int k = z; k < z + sizeZ; k++) {
                        num += counter.Count(this, new Point3(i, j, k));
                    }
                }
            }
            return num;
        }

        public void Replace(long oldValue, long newValue) {
            Dictionary<int, Cell> dictionary = new();
            foreach (KeyValuePair<int, Cell> item in m_cellsDictionary) {
                Cell value = item.Value;
                if (value.Value == oldValue) {
                    value.Value = newValue;
                }
                dictionary[item.Key] = value;
            }
            m_cellsDictionary = dictionary;
            m_cells = null;
        }

        public void CalculateBounds(out Point3 min, out Point3 max) {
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
            int key = Key(x, y, z);
            if (m_cellsDictionary.TryGetValue(key, out Cell value)) {
                return value.Value;
            }
            return null;
        }

        public void AddCell(int x, int y, int z, Brush brush) {
            long? num = brush.Paint(this, new Point3(x, y, z));
            if (num.HasValue) {
                AddCell(x, y, z, num.Value);
            }
        }

        public void AddCell(int x, int y, int z, long value) {
            m_cellsDictionary[Key(x, y, z)] = new Cell { X = (sbyte)x, Y = (sbyte)y, Z = (sbyte)z, Value = value };
            m_cells = null;
        }

        public void AddBox(int x,
            int y,
            int z,
            int sizeX,
            int sizeY,
            int sizeZ,
            Brush brush) {
            for (int i = x; i < x + sizeX; i++) {
                for (int j = y; j < y + sizeY; j++) {
                    for (int k = z; k < z + sizeZ; k++) {
                        AddCell(i, j, k, brush);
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
            Vector3 vector = new Vector3(x1, y1, z1) + new Vector3(0.5f);
            Vector3 vector2 = new Vector3(x2, y2, z2) + new Vector3(0.5f);
            Vector3 vector3 = 0.33f * Vector3.Normalize(vector2 - vector);
            int num = (int)MathF.Round(3f * Vector3.Distance(vector, vector2));
            Vector3 vector4 = vector;
            for (int i = 0; i < num; i++) {
                int x3 = Terrain.ToCell(vector4.X);
                int y3 = Terrain.ToCell(vector4.Y);
                int z3 = Terrain.ToCell(vector4.Z);
                AddBox(
                    x3,
                    y3,
                    z3,
                    sizeX,
                    sizeY,
                    sizeZ,
                    brush
                );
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
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ) {
                    long cellValueFast = terrain.GetCellValueFast(num, num2, num3);
                    if (onlyInValue == cellValueFast) {
                        terrain.SetCellValueFast(num, num2, num3, cell.Value);
                    }
                }
            }
        }

        public void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z) =>
            PaintFastAvoidWater(chunk, x, y, z, BuiltInBlocks.Water);

        internal void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z, int waterContents) =>
            PaintFastAvoidWater(chunk, x, y, z, waterContents, 0, TerrainColumn.Height);

        internal void PaintFastAvoidWater(TerrainColumn chunk, int x, int y, int z, int waterContents, int minY, int maxY) {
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
                        && SampleNeighborBlock(chunk, num - 1, num2, num3) != waterContents
                        && SampleNeighborBlock(chunk, num + 1, num2, num3) != waterContents
                        && SampleNeighborBlock(chunk, num, num2, num3 - 1) != waterContents
                        && SampleNeighborBlock(chunk, num, num2, num3 + 1) != waterContents
                        && (num2 == TerrainColumn.HeightMinusOne || chunk.GetCellContentsFast(num, num2 + 1, num3) != waterContents)) {
                        chunk.SetCellValueFast(num, num2, num3, cell.Value);
                    }
                }
            }
        }

        static int SampleNeighborBlock(TerrainColumn column, int x, int y, int z) {
            if (TerrainColumn.IsShaftValid(x, z)) {
                return column.GetCellContentsFast(x, y, z);
            }
            return column.Terrain?.GetGenerationBlock(column.Origin.X + x, y, column.Origin.Y + z) ?? BuiltInBlocks.Air;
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
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ
                    && terrain.GetCellContentsFast(num, num2, num3) != BuiltInBlocks.Water
                    && terrain.GetCellContents(num - 1, num2, num3) != BuiltInBlocks.Water
                    && terrain.GetCellContents(num + 1, num2, num3) != BuiltInBlocks.Water
                    && terrain.GetCellContents(num, num2, num3 - 1) != BuiltInBlocks.Water
                    && terrain.GetCellContents(num, num2, num3 + 1) != BuiltInBlocks.Water
                    && terrain.GetCellContents(num, num2 + 1, num3) != BuiltInBlocks.Water) {
                    terrain.SetCellValueFast(num, num2, num3, cell.Value);
                }
            }
        }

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
                int num = cell.X + x;
                int num2 = cell.Y + y;
                int num3 = cell.Z + z;
                if (num >= minX
                    && num < maxX
                    && num2 >= minY
                    && num2 < maxY
                    && num3 >= minZ
                    && num3 < maxZ) {
                    terrain.SetCellValueFast(num, num2, num3, cell.Value);
                }
            }
        }

        public void Paint(SubsystemTerrain terrain, int x, int y, int z) {
            ReadOnlySpan<Cell> cells = Cells;
            for (int i = 0; i < cells.Length; i++) {
                Cell cell = cells[i];
                int x2 = cell.X + x;
                int y2 = cell.Y + y;
                int z2 = cell.Z + z;
                terrain.ChangeCell(x2, y2, z2, cell.Value);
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
