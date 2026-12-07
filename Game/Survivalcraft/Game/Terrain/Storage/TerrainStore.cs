using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game;

public sealed class TerrainStore : IDisposable {
    const int ColumnMetadataSize = TerrainColumn.Size * TerrainColumn.Size * sizeof(int);

    [InlineArray(TerrainColumn.SlicesCount)]
    struct SectionBuffer {
        VoxelChunk m_firstSection;
    }

    readonly Lock m_lock = new();
    readonly VoxelSectionStorage m_storage;
    readonly string m_transientDirectory;
    int m_loadErrorReported;

    internal event Action<TerrainStore> LoadFailed;

    public TerrainStore(string directoryName) : this(new TerrainRegionStorage(directoryName)) { }

    internal TerrainStore(IRegionFileSystem files, string transientDirectory = null) {
        m_storage = new VoxelSectionStorage(files);
        m_transientDirectory = transientDirectory;
    }

    public static TerrainStore CreateTransient(string parentDirectory) {
        string directory = Storage.CombinePaths(parentDirectory, Path.GetRandomFileName());
        return new TerrainStore(new TerrainRegionStorage(directory), directory);
    }

    public void SaveChunk(TerrainColumn chunk) {
        if (chunk.UsesLocalSectionStreaming) {
            SaveResidentSections(chunk, chunk.DirtySectionMask);
            return;
        }
        int modificationCount = Volatile.Read(ref chunk.ModificationCounter);
        if (chunk.State > TerrainColumnState.InvalidContents4 && modificationCount > 0) {
            SaveChunkData(chunk);
            Interlocked.CompareExchange(ref chunk.ModificationCounter, 0, modificationCount);
        }
    }

    public bool LoadChunkData(TerrainColumn chunk) => LoadColumnData(chunk, restoreEdits: false);

    internal void RestoreColumnEdits(TerrainColumn chunk) {
        lock (chunk.SectionMutationLock) {
            LoadColumnData(chunk, restoreEdits: true);
        }
    }

    bool LoadColumnData(TerrainColumn chunk, bool restoreEdits) {
        try {
            lock (m_lock) {
                Span<byte> metadata = stackalloc byte[ColumnMetadataSize];
                if (!ReadColumnMetadata(chunk.Coords, metadata)) {
                    return false;
                }
                SectionBuffer sections = default;
                uint storedSections = 0;
                for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                    Point3 coordinates = new(chunk.Coords.X, sectionY, chunk.Coords.Y);
                    if (m_storage.TryLoad(coordinates, out sections[sectionY])) {
                        storedSections |= 1u << sectionY;
                    }
                }

                // 全部记录通过验证后再发布，避免区块因读到坏分段只更新一部分。
                ApplyColumnMetadata(chunk, metadata);
                for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                    uint bit = 1u << sectionY;
                    // 恢复编辑时保留缺失记录对应的生成结果，已保存的空气照常覆盖。
                    if (restoreEdits && (storedSections & bit) == 0) {
                        continue;
                    }
                    chunk.SetGeneratedSection(sectionY, sections[sectionY]);
                    if (restoreEdits) {
                        chunk.GeneratedSliceContentsHashes[sectionY] = 0;
                    }
                }
                if (restoreEdits) {
                    chunk.ResidentSectionMask |= storedSections;
                    chunk.RestoredSectionMask |= storedSections;
                }
                chunk.MarkTerrainEditsPersisted();
                return true;
            }
        }
        catch (Exception error) {
            ReportLoadError(chunk.Coords, error);
            throw;
        }
    }

    public void SaveChunkData(TerrainColumn chunk) {
        if (chunk.UsesLocalSectionStreaming) {
            SaveResidentSections(chunk, chunk.DirtySectionMask);
            return;
        }
        lock (m_lock) {
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                Point3 coordinates = new(chunk.Coords.X, sectionY, chunk.Coords.Y);
                m_storage.Save(coordinates, chunk.GetStoredVoxelChunk(sectionY));
            }
            // 新列最后写元数据记录，完整读取入口可在各分段写入后识别该列。
            WriteColumnMetadata(chunk);
        }
    }

    internal void SaveResidentSections(TerrainColumn chunk, uint mask) {
        lock (chunk.SectionMutationLock) {
            uint pending = mask & chunk.DirtySectionMask & chunk.ResidentSectionMask;
            if (pending == 0) {
                return;
            }
            lock (m_lock) {
                for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                    if ((pending & (1u << sectionY)) != 0) {
                        Point3 coordinates = new(chunk.Coords.X, sectionY, chunk.Coords.Y);
                        m_storage.Save(coordinates, chunk.GetStoredVoxelChunk(sectionY));
                    }
                }
                WriteColumnMetadata(chunk);
                chunk.DirtySectionMask &= ~pending;
            }
        }
    }

    public bool TryLoadSection(Point3 coordinates, out VoxelChunk section) {
        try {
            lock (m_lock) {
                return m_storage.TryLoad(coordinates, out section);
            }
        }
        catch (Exception error) {
            ReportLoadError(new Point2(coordinates.X, coordinates.Z), error);
            throw;
        }
    }

    internal bool TryCopySectionTopOffsets(Point3 coordinates, Span<byte> offsets) {
        try {
            lock (m_lock) {
                return m_storage.TryCopyTopmostBlockOffsets(coordinates, offsets);
            }
        }
        catch (Exception error) {
            ReportLoadError(new Point2(coordinates.X, coordinates.Z), error);
            throw;
        }
    }

    public void SaveSection(Point3 coordinates, VoxelChunk section) {
        lock (m_lock) {
            m_storage.Save(coordinates, section);
        }
    }

    public bool TryLoadColumnMetadata(TerrainColumn chunk) {
        try {
            lock (m_lock) {
                Span<byte> metadata = stackalloc byte[ColumnMetadataSize];
                if (!ReadColumnMetadata(chunk.Coords, metadata)) {
                    return false;
                }
                ApplyColumnMetadata(chunk, metadata);
                chunk.MarkTerrainEditsPersisted();
                return true;
            }
        }
        catch (Exception error) {
            ReportLoadError(chunk.Coords, error);
            throw;
        }
    }

    public void SaveColumnMetadata(TerrainColumn chunk) {
        lock (m_lock) {
            WriteColumnMetadata(chunk);
        }
    }

    bool ReadColumnMetadata(Point2 coordinates, Span<byte> metadata) {
        int size = m_storage.LoadColumnMetadata(coordinates, metadata);
        if (size == -1) {
            return false;
        }
        if (size != ColumnMetadataSize) {
            throw new InvalidDataException($"Invalid column metadata record length {size}.");
        }
        return true;
    }

    void WriteColumnMetadata(TerrainColumn chunk) {
        Span<byte> metadata = stackalloc byte[ColumnMetadataSize];
        int offset = 0;
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int shaft = chunk.GetShaftValueFast(x, z);
                BinaryPrimitives.WriteInt32LittleEndian(metadata[offset..], shaft);
                offset += sizeof(int);
            }
        }
        m_storage.SaveColumnMetadata(chunk.Coords, metadata);
        chunk.MarkTerrainEditsPersisted();
    }

    static void ApplyColumnMetadata(TerrainColumn chunk, ReadOnlySpan<byte> metadata) {
        int offset = 0;
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int shaft = BinaryPrimitives.ReadInt32LittleEndian(metadata[offset..]);
                offset += sizeof(int);
                chunk.SetShaftValueFast(x, z, shaft);
            }
        }
    }

    void ReportLoadError(Point2 coordinates, Exception error) {
        if (Interlocked.Exchange(ref m_loadErrorReported, 1) == 0) {
            Log.Error(ExceptionManager.MakeFullErrorMessage($"Error loading chunk ({coordinates.X},{coordinates.Y}).", error));
            LoadFailed?.Invoke(this);
        }
    }

    public void Dispose() {
        lock (m_lock) {
            m_storage.Dispose();
            if (m_transientDirectory != null) {
                Storage.DeleteDirectoryIfExists(m_transientDirectory, recursive: true);
            }
        }
    }
}
