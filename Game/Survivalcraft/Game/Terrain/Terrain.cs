using Engine;
using Engine.Voxels;

namespace Game {
    public class Terrain : IDisposable {
        public static VoxelWorldHeight WorldHeight { get; } = new(0, TerrainColumn.HeightMinusOne);

        public const int ContentsMask = VoxelValue.MaximumBlockId;

        public const long LightMask = (long)VoxelValue.MaximumLight << LightShift;

        public const int LightShift = VoxelValue.LightShift;

        public const long DataMask = (long)VoxelValue.MaximumData << DataShift;

        public const int DataShift = VoxelValue.DataShift;

        public const int TopHeightMask = 255;

        public const int TopHeightShift = 0;

        public const int TemperatureMask = 3840;

        public const int TemperatureShift = 8;

        public const int HumidityMask = 61440;

        public const int HumidityShift = 12;

        public const int BottomHeightMask = 16711680;

        public const int BottomHeightShift = 16;

        public const int SunlightHeightMask = -16777216;

        public const int SunlightHeightShift = 24;

        readonly VoxelColumnIndex<TerrainColumn> m_chunksByCoordinates = new();

        readonly object m_chunksLock = new();

        readonly HashSet<TerrainColumn> m_allocatedChunks = new(ReferenceEqualityComparer.Instance);

        volatile TerrainColumn[] m_allocatedChunksArray;
        volatile TerrainColumn[] m_orderedColumns;
        bool m_disposed;

        public int SeasonTemperature;

        public int SeasonHumidity;

        public virtual TerrainColumn[] AllocatedColumns {
            get {
                TerrainColumn[] snapshot = m_allocatedChunksArray;
                if (snapshot != null) {
                    return snapshot;
                }
                lock (m_chunksLock) {
                    return m_allocatedChunksArray ??= m_allocatedChunks.ToArray();
                }
            }
        }

        public virtual void Dispose() {
            TerrainColumn[] allocatedChunks;
            lock (m_chunksLock) {
                if (m_disposed) {
                    return;
                }

                m_disposed = true;
                allocatedChunks = m_allocatedChunks.ToArray();
                foreach (TerrainColumn allocatedChunk in allocatedChunks) {
                    m_chunksByCoordinates.TryRemove(allocatedChunk.Coords, allocatedChunk);
                }
                m_allocatedChunks.Clear();
                m_allocatedChunksArray = Array.Empty<TerrainColumn>();
                m_orderedColumns = Array.Empty<TerrainColumn>();
            }

            foreach (TerrainColumn allocatedChunk in allocatedChunks) {
                allocatedChunk.Dispose();
            }
        }

        public virtual TerrainColumn LoopColumns(int startChunkX, int startChunkZ, bool skipStartChunk, out bool hasLooped) {
            hasLooped = false;
            TerrainColumn[] columns = GetOrderedColumns();
            if (columns.Length == 0) {
                return null;
            }

            Point2 start = new(startChunkX, startChunkZ);
            int first = 0;
            int end = columns.Length;
            while (first < end) {
                int middle = first + (end - first) / 2;
                int comparison = ComparePoints(columns[middle].Coords, start);
                if (comparison < 0 || (comparison == 0 && skipStartChunk)) {
                    first = middle + 1;
                }
                else {
                    end = middle;
                }
            }
            hasLooped = first == columns.Length;
            return columns[hasLooped ? 0 : first];
        }

        TerrainColumn[] GetOrderedColumns() {
            TerrainColumn[] ordered = m_orderedColumns;
            if (ordered != null) {
                return ordered;
            }
            lock (m_chunksLock) {
                ordered = m_orderedColumns;
                if (ordered == null) {
                    ordered = m_allocatedChunks.ToArray();
                    Array.Sort(ordered, static (first, second) => ComparePoints(first.Coords, second.Coords));
                    m_orderedColumns = ordered;
                }
                return ordered;
            }
        }

        public virtual TerrainColumn LoopColumns(int startChunkX, int startChunkZ, bool skipStartChunk) =>
            LoopColumns(startChunkX, startChunkZ, skipStartChunk, out bool _);

        public virtual TerrainColumn GetColumnAtCoords(int chunkX, int chunkZ) => m_chunksByCoordinates.Find(new Point2(chunkX, chunkZ));

        public virtual TerrainColumn GetColumnAtCoords(Point2 p) => m_chunksByCoordinates.Find(p);

        public virtual TerrainColumn GetColumnAtCell(int x, int z) => GetColumnAtCoords(x >> TerrainColumn.SizeBits, z >> TerrainColumn.SizeBits);

        public virtual TerrainColumn GetColumnAtCell(Point2 p) => GetColumnAtCoords(p.X >> TerrainColumn.SizeBits, p.Y >> TerrainColumn.SizeBits);

        // 返回当前已分配的体素存储。缺列、越界和未分配的空气分段均返回 null。
        // 分段重建或卸载后，先前查询到的引用可能已从地形移除。
        public virtual VoxelChunk GetVoxelChunkAtCoords(int chunkX, int chunkY, int chunkZ) =>
            WorldHeight.IntersectsChunk(chunkY) ? GetColumnAtCoords(chunkX, chunkZ)?.GetStoredVoxelChunk(chunkY) : null;

        public virtual VoxelChunk GetVoxelChunkAtCoords(Point3 coordinates) =>
            GetVoxelChunkAtCoords(coordinates.X, coordinates.Y, coordinates.Z);

        public virtual VoxelChunk GetVoxelChunkAtCell(int x, int y, int z) =>
            WorldHeight.ContainsCell(y) ? GetColumnAtCell(x, z)?.GetStoredVoxelChunk(y >> VoxelChunk.SizeBits) : null;

        public virtual VoxelChunk GetVoxelChunkAtCell(Point3 point) =>
            GetVoxelChunkAtCell(point.X, point.Y, point.Z);

        public virtual TerrainColumn AllocateColumn(int chunkX, int chunkZ) {
            lock (m_chunksLock) {
                ObjectDisposedException.ThrowIf(m_disposed, this);
                if (GetColumnAtCoords(chunkX, chunkZ) != null) {
                    throw new InvalidOperationException("Chunk already allocated.");
                }
                TerrainColumn chunk = null;
                ModsManager.HookAction(
                    "OnTerrainColumnCreated",
                    loader => {
                        loader.OnTerrainColumnCreated(this, chunkX, chunkZ, ref chunk);
                        return false;
                    }
                );
                chunk ??= new(this, chunkX, chunkZ);
                if (chunk.Terrain != this || chunk.Coords != new Point2(chunkX, chunkZ)) {
                    throw new InvalidOperationException("Chunk does not belong to the requested terrain and coordinates.");
                }
                if (!m_chunksByCoordinates.TryAdd(chunk.Coords, chunk)) {
                    throw new InvalidOperationException("Chunk already allocated.");
                }
                m_allocatedChunks.Add(chunk);
                m_allocatedChunksArray = null;
                m_orderedColumns = null;
                return chunk;
            }
        }

        public virtual void FreeColumn(TerrainColumn chunk) {
            lock (m_chunksLock) {
                ObjectDisposedException.ThrowIf(m_disposed, this);
                if (!m_chunksByCoordinates.TryRemove(chunk.Coords, chunk)) {
                    throw new InvalidOperationException("Chunk not allocated.");
                }
                m_allocatedChunks.Remove(chunk);
                m_allocatedChunksArray = null;
                m_orderedColumns = null;
            }
            chunk.Dispose();
        }

        public static int ComparePoints(Point2 c1, Point2 c2) {
            int z = c1.Y.CompareTo(c2.Y);
            return z != 0 ? z : c1.X.CompareTo(c2.X);
        }

        public static Point2 ToChunk(Vector2 p) => ToChunk(ToCell(p.X), ToCell(p.Y));

        public static Point2 ToChunk(int x, int z) => new(x >> TerrainColumn.SizeBits, z >> TerrainColumn.SizeBits);

        public static int ToCell(float x) => (int)MathF.Floor(x);

        public static Point2 ToCell(float x, float y) => new((int)MathF.Floor(x), (int)MathF.Floor(y));

        public static Point2 ToCell(Vector2 p) => new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y));

        public static Point3 ToCell(float x, float y, float z) => new((int)MathF.Floor(x), (int)MathF.Floor(y), (int)MathF.Floor(z));

        public static Point3 ToCell(Vector3 p) => new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));

        public virtual bool IsCellValid(int x, int y, int z) => WorldHeight.ContainsCell(y);

        public virtual bool IsCellValid(Point3 p) => WorldHeight.ContainsCell(p.Y);

        public virtual long GetCellValue(int x, int y, int z) => !IsCellValid(x, y, z) ? 0 : GetCellValueFast(x, y, z);

        public virtual long GetCellValue(Point3 p) => !IsCellValid(p) ? 0 : GetCellValueFast(p);

        public virtual int GetCellContents(int x, int y, int z) => !IsCellValid(x, y, z) ? 0 : GetCellContentsFast(x, y, z);

        public virtual int GetCellContents(Point3 p) => !IsCellValid(p) ? 0 : GetCellContentsFast(p);

        public virtual int GetCellLight(int x, int y, int z) => !IsCellValid(x, y, z) ? 0 : GetCellLightFast(x, y, z);

        public virtual int GetCellLight(Point3 p) => !IsCellValid(p) ? 0 : GetCellLightFast(p);

        public virtual long GetCellValueFast(int x, int y, int z) => GetColumnAtCell(x, z)?.GetCellValueFast(x & 0xF, y, z & 0xF) ?? 0;

        public virtual long GetCellValueFast(Point3 p) => WorldHeight.ContainsCell(p.Y) ? GetCellValueFast(p.X, p.Y, p.Z) : 0;

        public virtual long GetCellValueFastChunkExists(int x, int y, int z) => GetColumnAtCell(x, z).GetCellValueFast(x & 0xF, y, z & 0xF);

        public virtual long GetCellValueFastChunkExists(Point3 p) {
            if (!WorldHeight.ContainsCell(p.Y)) {
                throw new ArgumentOutOfRangeException(nameof(p));
            }
            return GetCellValueFastChunkExists(p.X, p.Y, p.Z);
        }

        public virtual int GetCellContentsFast(int x, int y, int z) => ExtractContents(GetCellValueFast(x, y, z));

        public virtual int GetCellContentsFast(Point3 p) => ExtractContents(GetCellValueFast(p));

        internal int GetGenerationBlock(int x, int y, int z) =>
            WorldHeight.ContainsCell(y)
                ? GetColumnAtCell(x, z)?.GetGenerationBlock(x & TerrainColumn.SizeMinusOne, y, z & TerrainColumn.SizeMinusOne) ?? 0
                : 0;

        public virtual int GetCellLightFast(int x, int y, int z) => ExtractLight(GetCellValueFast(x, y, z));

        public virtual int GetCellLightFast(Point3 p) => ExtractLight(GetCellValueFast(p));

        public virtual void SetCellValueFast(int x, int y, int z, long value) => GetColumnAtCell(x, z)?.SetCellValueFast(x & 0xF, y, z & 0xF, value);

        public virtual void SetCellValueFast(Point3 p, long value) => GetColumnAtCell(p.X, p.Z)?.SetCellValueFast(p.X & 0xF, p.Y, p.Z & 0xF, value);

        public virtual int CalculateTopmostCellHeight(int x, int z) => GetColumnAtCell(x, z)?.CalculateTopmostCellHeight(x & 0xF, z & 0xF) ?? 0;

        public virtual int CalculateTopmostCellHeight(Point2 p) => GetColumnAtCell(p.X, p.Y)?.CalculateTopmostCellHeight(p.X & 0xF, p.Y & 0xF) ?? 0;

        public virtual int GetShaftValue(int x, int z) => GetColumnAtCell(x, z)?.GetShaftValueFast(x & 0xF, z & 0xF) ?? 0;

        public virtual int GetShaftValue(Point2 p) => GetColumnAtCell(p.X, p.Y)?.GetShaftValueFast(p.X & 0xF, p.Y & 0xF) ?? 0;

        public virtual void SetShaftValue(int x, int z, int value) => GetColumnAtCell(x, z)?.SetShaftValueFast(x & 0xF, z & 0xF, value);

        public virtual void SetShaftValue(Point2 p, int value) => GetColumnAtCell(p.X, p.Y)?.SetShaftValueFast(p.X & 0xF, p.Y & 0xF, value);

        public virtual int GetTemperature(int x, int z) => ExtractTemperature(GetShaftValue(x, z));

        public virtual int GetTemperature(Point2 p) => ExtractTemperature(GetShaftValue(p));

        public virtual void SetTemperature(int x, int z, int temperature) => SetShaftValue(x, z, ReplaceTemperature(GetShaftValue(x, z), temperature));

        public virtual void SetTemperature(Point2 p, int temperature) => SetShaftValue(p, ReplaceTemperature(GetShaftValue(p), temperature));

        public virtual int GetHumidity(int x, int z) => ExtractHumidity(GetShaftValue(x, z));

        public virtual int GetHumidity(Point2 p) => ExtractHumidity(GetShaftValue(p));

        public virtual void SetHumidity(int x, int z, int humidity) => SetShaftValue(x, z, ReplaceHumidity(GetShaftValue(x, z), humidity));

        public virtual int GetTopHeight(int x, int z) => ExtractTopHeight(GetShaftValue(x, z));

        public virtual void SetTopHeight(int x, int z, int topHeight) => SetShaftValue(x, z, ReplaceTopHeight(GetShaftValue(x, z), topHeight));

        public virtual int GetBottomHeight(int x, int z) => ExtractBottomHeight(GetShaftValue(x, z));

        public virtual void SetBottomHeight(int x, int z, int bottomHeight) => SetShaftValue(x, z, ReplaceBottomHeight(GetShaftValue(x, z), bottomHeight));

        public virtual int GetSunlightHeight(int x, int z) => ExtractSunlightHeight(GetShaftValue(x, z));

        public virtual int GetSunlightHeight(Point2 p) => ExtractSunlightHeight(GetShaftValue(p));

        public virtual void SetSunlightHeight(int x, int z, int sunlightHeight) => SetShaftValue(x, z, ReplaceSunlightHeight(GetShaftValue(x, z), sunlightHeight));

        public virtual void SetSunlightHeight(Point2 p, int sunlightHeight) => SetShaftValue(p, ReplaceSunlightHeight(GetShaftValue(p), sunlightHeight));

        public static long MakeBlockValue(int contents) => contents & ContentsMask;

        public static long MakeBlockValue(int contents, int light, int data) =>
            (uint)(contents & ContentsMask) | (((long)light << LightShift) & LightMask) | (((long)data << DataShift) & DataMask);

        public static int ExtractContents(long value) => (int)(value & ContentsMask);

        public static int ExtractLight(long value) => (int)((value & LightMask) >> LightShift);

        public static int ExtractData(long value) => (int)((value & DataMask) >> DataShift);

        public static int ExtractTopHeight(int value) => value & TopHeightMask;

        public static int ExtractBottomHeight(int value) => (value & BottomHeightMask) >> BottomHeightShift;

        public static int ExtractSunlightHeight(int value) => value >>> SunlightHeightShift;

        public static int ExtractHumidity(int value) => (value & HumidityMask) >> HumidityShift;

        public static int ExtractTemperature(int value) => (value & TemperatureMask) >> TemperatureShift;

        public static long ReplaceContents(long value, int contents) => value ^ ((value ^ contents) & ContentsMask);

        public static long ReplaceContents(int contents) => contents & ContentsMask;

        public static long ReplaceLight(long value, int light) => value ^ ((value ^ ((long)light << LightShift)) & LightMask);

        public static long ReplaceData(long value, int data) => value ^ ((value ^ ((long)data << DataShift)) & DataMask);

        public static int ReplaceTopHeight(int value, int topHeight) => value ^ ((value ^ topHeight) & TopHeightMask);

        public static int ReplaceBottomHeight(int value, int bottomHeight) =>
            value ^ ((value ^ (bottomHeight << BottomHeightShift)) & BottomHeightMask);

        public static int ReplaceSunlightHeight(int value, int sunlightHeight) => (value & 16777215) | (sunlightHeight << SunlightHeightShift);

        public static int ReplaceHumidity(int value, int humidity) => value ^ ((value ^ (humidity << HumidityShift)) & HumidityMask);

        public static int ReplaceTemperature(int value, int temperature) => value ^ ((value ^ (temperature << TemperatureShift)) & TemperatureMask);

        public virtual int GetSeasonalTemperature(int x, int z) => Math.Max(GetTemperature(x, z) + SeasonTemperature, 0);

        public virtual int GetSeasonalTemperature(int shaftValue) => Math.Max(ExtractTemperature(shaftValue) + SeasonTemperature, 0);

        public virtual int GetSeasonalHumidity(int x, int z) => Math.Max(GetHumidity(x, z) + SeasonHumidity, 0);

        public virtual int GetSeasonalHumidity(int shaftValue) => Math.Max(ExtractHumidity(shaftValue) + SeasonHumidity, 0);
    }
}
