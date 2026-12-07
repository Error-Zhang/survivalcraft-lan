using System.Buffers;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Engine.Voxels;

namespace Game {
    public sealed class TerrainColumn : IDisposable {
        public const int SizeBits = VoxelChunk.SizeBits;

        public const int Size = VoxelChunk.Size;

        public const int HeightBits = 8;

        public const int Height = 256;

        public const int CellCount = Size * Size * Height;

        public const int SizeMinusOne = 15;

        public const int HeightMinusOne = 255;

        public const int SliceHeight = VoxelChunk.Size;

        public const int SlicesCount = Height / SliceHeight;

        [InlineArray(SlicesCount)]
        internal struct SectionBuffer {
            VoxelChunk m_firstSection;
        }

        public Terrain Terrain;

        public readonly Point2 Coords;

        public Point2 Origin;

        public BoundingBox BoundingBox;

        public Vector2 Center;

        public TerrainColumnState State;

        public TerrainColumnState ThreadState;

        public bool WasDowngraded;

        public TerrainColumnState? DowngradedState;

        public bool WasUpgraded;

        public TerrainColumnState? UpgradedState;

        public int ModificationCounter;

        public float[] HazeEnds = new float[4];

        public bool AreBehaviorsNotified;

        public bool IsLoaded;

        public volatile bool NewGeometryData;

        public TerrainColumnGeometry Geometry = new();

        readonly VoxelChunkColumn m_sections;
        volatile bool m_hasPersistedTerrainEdits;

        public int[] Shafts;

        internal Span<int> ShaftValues => Shafts.AsSpan(0, Size * Size);

        public TerrainGeometry[] ChunkSliceGeometries = new TerrainGeometry[SlicesCount];

        public DynamicArray<TerrainColumnGeometry.Buffer> Buffers = [];

        public int[] SliceContentsHashes = new int[SlicesCount];

        public int[] GeneratedSliceContentsHashes = new int[SlicesCount];

        public bool IsRequested { get; set; }
        internal uint VisibleSectionMask { get; set; }
        internal uint RequestedSectionMask { get; set; }
        internal uint NetworkSectionMask { get; set; }
        internal bool TracksNetworkShaftChanges { get; set; }
        internal HashSet<byte> PendingFlatTopShafts { get; set; }
        internal bool UsesLocalSectionStreaming { get; set; }
        internal bool PendingColumnEdits { get; set; }
        internal VoxelSectionArchive ParkedSections { get; set; }
        internal uint ResidentSectionMask { get; set; }
        internal uint RestoredSectionMask { get; set; }
        internal uint NotifiedSectionMask { get; set; }
        internal uint DirtySectionMask { get; set; }
        internal Lock SectionMutationLock { get; } = new();

        // 编辑历史来自当前脏分段或已保存的列记录，与区块加载状态相互独立。
        internal bool HasTerrainEdits {
            get {
                lock (SectionMutationLock) {
                    return DirtySectionMask != 0 || m_hasPersistedTerrainEdits;
                }
            }
        }

        internal void MarkTerrainEditsPersisted() => m_hasPersistedTerrainEdits = true;

        public int LightPropagationMask { get; set; }

        public Dictionary<Texture2D, TerrainGeometry> Draws = [];

        public TerrainColumn(Terrain terrain, int x, int z) {
            ArgumentOutOfRangeException.ThrowIfLessThan(x, VoxelChunk.MinimumChunkCoordinate);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(x, VoxelChunk.MaximumChunkCoordinate);
            ArgumentOutOfRangeException.ThrowIfLessThan(z, VoxelChunk.MinimumChunkCoordinate);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(z, VoxelChunk.MaximumChunkCoordinate);
            Terrain = terrain;
            Coords = new Point2(x, z);
            m_sections = new VoxelChunkColumn(Coords, 0, SlicesCount);
            Origin = new Point2(x * Size, z * Size);
            GetColumnBounds(Origin.X, out float minX, out float maxX);
            GetColumnBounds(Origin.Y, out float minZ, out float maxZ);
            BoundingBox = new BoundingBox(new Vector3(minX, 0f, minZ), new Vector3(maxX, Height, maxZ));
            Center = new Vector2(Origin.X + Size / 2, Origin.Y + Size / 2);
            Shafts = ArrayPool<int>.Shared.Rent(Size * Size);
            ShaftValues.Clear();
        }

        static void GetColumnBounds(int origin, out float min, out float max) {
            // 顶部 X/Z 边界允许刚好超出最后一个可表示的整数格坐标。
            long end = (long)origin + Size;
            min = origin;
            max = end;
            // 浮点精度不足时向外舍入，避免剔除区块边缘。
            if ((double)min > origin) {
                min = MathF.BitDecrement(min);
            }
            if ((double)max < end) {
                max = MathF.BitIncrement(max);
            }
        }

        public void DisposeVertexIndexBuffers() {
            foreach (TerrainColumnGeometry.Buffer b in Buffers) {
                b.Dispose();
            }
            Buffers.Clear();
        }

        public void InvalidateSliceContentsHashes() {
            for (int i = 0; i < GeneratedSliceContentsHashes.Length; i++) {
                GeneratedSliceContentsHashes[i] = 0;
            }
        }

        public void CopySliceContentsHashes() {
            for (int i = 0; i < GeneratedSliceContentsHashes.Length; i++) {
                GeneratedSliceContentsHashes[i] = SliceContentsHashes[i];
            }
        }

        public void Dispose() {
            if (Geometry == null) {
                return;
            }
            DisposeVertexIndexBuffers();
            for (int section = 0; section < ChunkSliceGeometries.Length; section++) {
                Utilities.Dispose(ref ChunkSliceGeometries[section]);
            }
            Geometry = null;
            m_sections.Clear();
            ParkedSections = null;
            int[] shafts = Shafts;
            Shafts = null;
            ArrayPool<int>.Shared.Return(shafts);
        }

        public static bool IsCellValid(int x, int y, int z) {
            if (x >= 0
                && x < Size
                && y >= 0
                && y < Height
                && z >= 0) {
                return z < Size;
            }
            return false;
        }

        public static bool IsShaftValid(int x, int z) {
            if (x >= 0
                && x < Size
                && z >= 0) {
                return z < Size;
            }
            return false;
        }

        public static int CalculateCellIndex(int x, int y, int z) {
            if (y is >= 0 and < Height) {
                return y | (x << HeightBits) | (z << 12);
            }
            int absY = Math.Abs(y);
            int yUpperBits = absY >> HeightBits;
            if (yUpperBits > 0x7FFF) {
                throw new ArgumentOutOfRangeException(nameof(y), "Height is too large.");
            }
            int yLower8Bits = absY & 0xFF;
            yUpperBits = yUpperBits & 0x7FFF;
            return ((y < 0 ? 1 : 0) << 31) | (yUpperBits << 16) | (z << 12) | (x << HeightBits) | yLower8Bits;
        }

        public int CalculateTopmostCellHeight(int x, int z) =>
            m_sections.TryGetTopmostBlock(x, z, out int height) ? height : 0;

        internal int CalculateTopmostCellHeight(int x, int z, int maximumY) =>
            m_sections.TryGetTopmostBlock(x, z, maximumY, out int height) ? height : 0;

        public long GetCellValueFast(int index) => ReadCell(index);

        public long GetCellValueFast(int x, int y, int z) => ReadCell(y + x * Height + z * Height * Size);

        public long GetCellValueFast(Point3 p) => ReadCell(p.Y + p.X * Height + p.Z * Height * Size);

        public void SetCellValueFast(int x, int y, int z, long value) => WriteCell(y + x * Height + z * Height * Size, value);

        public void SetCellValueFast(Point3 p, long value) => WriteCell(p.Y + p.X * Height + p.Z * Height * Size, value);

        public void SetCellValueFast(int index, long value) => WriteCell(index, value);

        internal VoxelChunk GetStoredVoxelChunk(int chunkY) => m_sections.GetChunk(chunkY);

        internal void SetGeneratedSection(int sectionY, VoxelChunk section) {
            if (section == null) {
                ClearGeneratedSection(sectionY);
            }
            else {
                WriteGeneratedSection(section);
            }
        }

        internal int GetGenerationBlock(int localX, int y, int localZ) {
            int section = y >> VoxelChunk.SizeBits;
            int cellIndex = ((localZ * Size + localX) << VoxelChunk.SizeBits) | (y & SizeMinusOne);
            VoxelChunk live = m_sections.GetChunk(section);
            return live != null ? live.GetCell(cellIndex).BlockId : ParkedSections?.ReadCell(section, cellIndex).BlockId ?? 0;
        }

        // 移交分段所有权后，生成器或加载器不再写入该分段。
        internal void WriteGeneratedSection(VoxelChunk section) {
            Point3 coordinates = section.Coordinates;
            if (coordinates.X != Coords.X || coordinates.Z != Coords.Y || unchecked((uint)coordinates.Y) >= SlicesCount) {
                throw new ArgumentException("体素分段坐标不属于当前地形区块。", nameof(section));
            }

            bool empty = section.TryCompactUniform(out VoxelValue uniform) && uniform == default;
            m_sections.SetChunk(coordinates.Y, empty ? null : section);
        }

        // 仅替换以常量表示的空气分段。并发单元格写入会将其展开并使整体替换失败。
        internal bool TrySetUniformAirLight(int sectionY, int skylightValue) {
            ArgumentOutOfRangeException.ThrowIfNegative(sectionY);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sectionY, SlicesCount);
            return m_sections.TrySetUniformAirLight(sectionY, skylightValue);
        }

        internal void ClearGeneratedSection(int sectionY) {
            if (unchecked((uint)sectionY) >= SlicesCount) {
                throw new ArgumentOutOfRangeException(nameof(sectionY));
            }

            m_sections.SetChunk(sectionY, null);
        }

        long ReadCell(int index) => (long)m_sections.GetCell(GetSectionIndex(index), GetSectionCellIndex(index)).Packed;

        void WriteCell(int index, long value) =>
            m_sections.SetCell(GetSectionIndex(index), GetSectionCellIndex(index), VoxelValue.FromPacked(unchecked((ulong)value)));

        static int GetSectionIndex(int index) {
            if (unchecked((uint)index) >= CellCount) {
                throw new IndexOutOfRangeException();
            }

            return (index >> VoxelChunk.SizeBits) & (SlicesCount - 1);
        }

        // 旧扁平索引按 Z、X、Y 排列，将 Y 的高位去掉即可定位分段内的单元格。
        static int GetSectionCellIndex(int index) => ((index >> HeightBits) << VoxelChunk.SizeBits) | (index & (SliceHeight - 1));

        public int GetCellContentsFast(int x, int y, int z) => Terrain.ExtractContents(GetCellValueFast(x, y, z));

        public int GetCellContentsFast(Point3 p) => Terrain.ExtractContents(GetCellValueFast(p));

        public int GetCellLightFast(int x, int y, int z) => Terrain.ExtractLight(GetCellValueFast(x, y, z));

        public int GetCellLightFast(Point3 p) => Terrain.ExtractLight(GetCellValueFast(p));

        public int GetShaftValueFast(int x, int z) => Shafts[x + z * Size];

        public int GetShaftValueFast(Point2 p) => Shafts[p.X + p.Y * Size];

        public void SetShaftValueFast(int x, int z, int value) => Shafts[x + z * Size] = value;

        public void SetShaftValueFast(Point2 p, int value) => Shafts[p.X + p.Y * Size] = value;

        public int GetTemperatureFast(int x, int z) => Terrain.ExtractTemperature(GetShaftValueFast(x, z));

        public int GetTemperatureFast(Point2 p) => Terrain.ExtractTemperature(GetShaftValueFast(p));

        public void SetTemperatureFast(int x, int z, int temperature) => SetShaftValueFast(x, z, Terrain.ReplaceTemperature(GetShaftValueFast(x, z), temperature));

        public void SetTemperatureFast(Point2 p, int temperature) => SetShaftValueFast(p, Terrain.ReplaceTemperature(GetShaftValueFast(p), temperature));

        public int GetHumidityFast(int x, int z) => Terrain.ExtractHumidity(GetShaftValueFast(x, z));

        public int GetHumidityFast(Point2 p) => Terrain.ExtractHumidity(GetShaftValueFast(p));

        public void SetHumidityFast(int x, int z, int humidity) => SetShaftValueFast(x, z, Terrain.ReplaceHumidity(GetShaftValueFast(x, z), humidity));

        public void SetHumidityFast(Point2 p, int humidity) => SetShaftValueFast(p, Terrain.ReplaceHumidity(GetShaftValueFast(p), humidity));

        public int GetTopHeightFast(int x, int z) => Terrain.ExtractTopHeight(GetShaftValueFast(x, z));

        public int GetTopHeightFast(Point2 p) => Terrain.ExtractTopHeight(GetShaftValueFast(p));

        public void SetTopHeightFast(int x, int z, int topHeight) => SetShaftValueFast(x, z, Terrain.ReplaceTopHeight(GetShaftValueFast(x, z), topHeight));

        public void SetTopHeightFast(Point2 p, int topHeight) => SetShaftValueFast(p, Terrain.ReplaceTopHeight(GetShaftValueFast(p), topHeight));

        public int GetBottomHeightFast(int x, int z) => Terrain.ExtractBottomHeight(GetShaftValueFast(x, z));

        public int GetBottomHeightFast(Point2 p) => Terrain.ExtractBottomHeight(GetShaftValueFast(p));

        public void SetBottomHeightFast(int x, int z, int bottomHeight) => SetShaftValueFast(x, z, Terrain.ReplaceBottomHeight(GetShaftValueFast(x, z), bottomHeight));

        public void SetBottomHeightFast(Point2 p, int bottomHeight) => SetShaftValueFast(p, Terrain.ReplaceBottomHeight(GetShaftValueFast(p), bottomHeight));

        public int GetSunlightHeightFast(int x, int z) => Terrain.ExtractSunlightHeight(GetShaftValueFast(x, z));

        public int GetSunlightHeightFast(Point2 p) => Terrain.ExtractSunlightHeight(GetShaftValueFast(p));

        public void SetSunlightHeightFast(int x, int z, int sunlightHeight) => SetShaftValueFast(x, z, Terrain.ReplaceSunlightHeight(GetShaftValueFast(x, z), sunlightHeight));

        public void SetSunlightHeightFast(Point2 p, int sunlightHeight) => SetShaftValueFast(p, Terrain.ReplaceSunlightHeight(GetShaftValueFast(p), sunlightHeight));

    }
}
