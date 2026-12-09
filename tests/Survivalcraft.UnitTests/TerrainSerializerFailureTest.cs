using Engine;
using Engine.Voxels;
using Game;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainSerializerFailureTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-terrain-load-");

    [Fact]
    public void MissingRecordReturnsFalse() {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        Assert.False(serializer.LoadChunkData(chunk));

        WriteRegionDirectoryEntry(0, 0);
        Assert.False(serializer.LoadChunkData(chunk));
        Assert.False(chunk.HasTerrainEdits);
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    public void InvalidRegionDirectoryEntryIsNotMissing(int offset, int size) {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        WriteRegionDirectoryEntry(offset, size);

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 0)]
    [InlineData(6, 4)]
    public void InvalidRleRecordIsNotLoaded(int recordLength, int highByte) {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        serializer.SaveColumnMetadata(chunk);
        serializer.SaveSection(Point3.Zero, new VoxelChunk(Point3.Zero, new VoxelValue(4095)));
        byte[] payload = new byte[1 + recordLength];
        payload[0] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(1), (uint)Terrain.MakeBlockValue(1, 15, 0));
        if (recordLength >= 5) {
            payload[5] = (byte)highByte;
        }
        WriteRegionDirectoryEntry(2052, payload.Length, name: "Region 0,1,0.dat", payload: payload);

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
        Assert.Equal(0L, chunk.GetCellValueFast(0));
    }

    [Fact]
    public void StorageIoFailurePropagates() {
        IOException failure = new("Read failure");
        using TerrainStore serializer = new(new TestFiles(failure));
        using TerrainColumn chunk = new(null, 0, 0);

        Assert.Same(failure, Assert.Throws<IOException>(() => serializer.LoadChunkData(chunk)));
    }

    [Fact]
    public void SaveFailureKeepsTheChunkDirty() {
        using TerrainStore serializer = new(new TestFiles());
        using TerrainColumn chunk = new(null, 0, 0) { State = TerrainColumnState.Valid, ModificationCounter = 1 };

        Assert.Throws<NotSupportedException>(() => serializer.SaveChunk(chunk));
        Assert.Equal(1, chunk.ModificationCounter);
    }

    [Fact]
    public void ResidentSaveFailureKeepsTheSectionDirty() {
        using TerrainStore serializer = new(new TestFiles());
        using TerrainColumn chunk = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 2,
            DirtySectionMask = 2
        };
        Assert.Throws<NotSupportedException>(() => serializer.SaveChunk(chunk));
        Assert.Equal(2u, chunk.DirtySectionMask);
    }

    [Fact]
    public void FailedMetadataWriteDoesNotMarkColumnAsEdited() {
        using TerrainStore store = new(new TestFiles());
        using TerrainColumn column = new(null, 0, 0);

        Assert.Throws<NotSupportedException>(() => store.SaveColumnMetadata(column));
        Assert.False(column.HasTerrainEdits);
    }

    [Fact]
    public void TerrainEditHistorySurvivesSaveAndMetadataReload() {
        using TerrainColumn column = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 2,
            IsLoaded = true
        };
        column.WriteGeneratedSection(new VoxelChunk(Point3.UnitY, new VoxelValue(1)));
        using (TerrainStore store = new(m_directory.FullName)) {
            Assert.False(column.HasTerrainEdits);
            store.SaveChunk(column);
            Assert.False(store.TryLoadColumnMetadata(column));
            Assert.False(column.HasTerrainEdits);

            column.ClearGeneratedSection(1);
            column.DirtySectionMask = 2;
            Assert.True(column.HasTerrainEdits);
            store.SaveChunk(column);
            Assert.Equal(0u, column.DirtySectionMask);
            Assert.True(column.HasTerrainEdits);
        }

        using TerrainStore reopened = new(m_directory.FullName);
        using TerrainColumn restored = new(null, 0, 0);
        Assert.True(reopened.TryLoadColumnMetadata(restored));
        Assert.True(restored.HasTerrainEdits);
        Assert.True(reopened.TryLoadSection(Point3.UnitY, out VoxelChunk stored));
        Assert.Null(stored);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StandardLoadingOnlySkipsGenerationForACompleteSavedColumn(bool complete) {
        using TerrainStore store = new(m_directory.FullName);
        using TerrainColumn saved = new(null, -4, 6);
        saved.SetShaftValueFast(0, 0, 321);
        saved.SetCellValueFast(0, 0, 0, 4095);
        if (complete) {
            store.SaveChunkData(saved);
        }
        else {
            store.SaveColumnMetadata(saved);
            store.SaveSection(new Point3(saved.Coords.X, 0, saved.Coords.Y), saved.GetStoredVoxelChunk(0));
        }

        BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.TerrainRules.BiomeSize = 1f;
        project.RegisterSubsystem(new SubsystemGameInfo { WorldSeed = 71983, WorldSettings = settings });
        project.RegisterSubsystem(new SubsystemBottomSuckerBlockBehavior());
        SubsystemTerrain terrain = new() { m_project = project };
        terrain.BindDependencies();
        StandardTerrainGenerator generator = new(terrain);
        using TerrainUpdater updater = CreateUpdater(store, generator);
        using TerrainColumn column = new(null, saved.Coords.X, saved.Coords.Y);
        column.SetShaftValueFast(0, 0, 123);
        column.SetCellValueFast(0, 0, 0, 7);

        updater.UpdateChunkSingleStep(column, 0);

        Assert.Equal(complete ? TerrainColumnState.InvalidLight : TerrainColumnState.InvalidContents1, column.ThreadState);
        Assert.Equal(complete, column.IsLoaded);
        Assert.Equal(complete, column.HasTerrainEdits);
        Assert.Equal(complete ? 321 : 123, column.GetShaftValueFast(0, 0));
        Assert.Equal(complete ? 4095 : 7, column.GetCellContentsFast(0, 0, 0));
        Assert.Equal(complete ? (1u << TerrainColumn.SlicesCount) - 1 : 0u, column.RestoredSectionMask);
        Assert.Null(column.GetStoredVoxelChunk(1));
    }

    [Fact]
    public void SecondSectionWriteFailureKeepsBothEditsPendingForRetry() {
        FaultingRegionFiles files = new(m_directory) { FailNextWrite = true };
        using TerrainStore store = new(files);
        using TerrainColumn column = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 3,
            DirtySectionMask = 3
        };
        column.SetCellValueFast(0, 0, 0, 5);
        column.SetCellValueFast(0, VoxelChunk.Size, 0, 6);
        column.SetShaftValueFast(0, 0, 123);

        Assert.Same(files.Failure, Assert.Throws<IOException>(() => store.SaveChunk(column)));
        Assert.Equal(3u, column.DirtySectionMask);
        Assert.True(store.TryLoadSection(Point3.Zero, out _));
        Assert.False(store.TryLoadSection(Point3.UnitY, out _));
        using TerrainColumn restored = new(null, 0, 0);
        Assert.False(store.TryLoadColumnMetadata(restored));
        Assert.False(restored.HasTerrainEdits);

        store.SaveChunk(column);
        Assert.Equal(0u, column.DirtySectionMask);
        Assert.True(column.HasTerrainEdits);
        Assert.True(store.LoadChunkData(restored));
        Assert.True(restored.HasTerrainEdits);
        Assert.Equal(5L, restored.GetCellValueFast(0, 0, 0));
        Assert.Equal(6L, restored.GetCellValueFast(0, VoxelChunk.Size, 0));
        Assert.Equal(123, restored.GetShaftValueFast(0, 0));
    }

    [Fact]
    public void FailedInitialParkingKeepsTheGeneratedColumnAvailableForRetry() {
        FaultingRegionFiles files = new(m_directory) { FailNextWrite = true };
        using TerrainStore store = new(files);
        using Terrain world = new();
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((0, new AirBlock()), (1, new CubeBlock()));
        TerrainUpdater updater = CreateUpdater(store, new CountingSectionGenerator(), world, BlockRegistry.Current);
        try {
            TerrainColumn column = world.AllocateColumn(0, 0);
            column.State = TerrainColumnState.InvalidPropagatedLight;
            column.ThreadState = TerrainColumnState.InvalidPropagatedLight;
            column.RequestedSectionMask = 1u << 4;
            column.ResidentSectionMask = 1;
            column.DirtySectionMask = 3;
            long first = Terrain.MakeBlockValue(1, 7, 5);
            long second = Terrain.MakeBlockValue(1, 9, 6);
            column.SetCellValueFast(0, 0, 0, first);
            column.SetCellValueFast(0, VoxelChunk.Size, 0, second);
            column.SetCellValueFast(0, 4 * VoxelChunk.Size, 0, 1);

            Assert.Same(files.Failure, Assert.Throws<IOException>(() => updater.UpdateChunkSingleStep(column, 0)));
            Assert.Equal(TerrainColumnState.InvalidPropagatedLight, column.ThreadState);
            Assert.False(column.UsesLocalSectionStreaming);
            Assert.Null(column.ParkedSections);
            Assert.Equal(1u, column.ResidentSectionMask);
            Assert.Equal(3u, column.DirtySectionMask);
            Assert.Equal(first, column.GetCellValueFast(0, 0, 0));
            Assert.True(updater.TryGetResidentCell(new Point3(0, VoxelChunk.Size, 0), out long beforeRetry));
            Assert.Equal(second, beforeRetry);

            updater.UpdateChunkSingleStep(column, 0);

            Assert.Equal(TerrainColumnState.InvalidVertices1, column.ThreadState);
            Assert.True(column.UsesLocalSectionStreaming);
            Assert.Equal(1u << 4, column.ResidentSectionMask);
            Assert.Equal(0u, column.DirtySectionMask);
            Assert.Null(column.GetStoredVoxelChunk(0));
            Assert.Null(column.GetStoredVoxelChunk(1));
            Assert.False(updater.TryGetResidentCell(new Point3(0, VoxelChunk.Size, 0), out _));
            Assert.Equal(1, column.GetCellContentsFast(0, 4 * VoxelChunk.Size, 0));
            Assert.True(column.ParkedSections.TryRestore(0, out VoxelChunk archivedFirst));
            Assert.True(column.ParkedSections.TryRestore(1, out VoxelChunk archivedSecond));
            Assert.Equal(first, (long)archivedFirst.GetCell(0).Packed);
            Assert.Equal(second, (long)archivedSecond.GetCell(0).Packed);
            Assert.True(column.ParkedSections.TryRestore(2, out VoxelChunk archivedAir));
            Assert.Null(archivedAir);
        }
        finally {
            updater.Dispose();
        }
    }

    [Fact]
    public void SecondSectionReadFailureRetriesEditsWithoutRegeneratingOrNotifying() {
        FaultingRegionFiles files = new(m_directory);
        VoxelValue savedValue = new(4095, data: 262143);
        using (TerrainStore writer = new(files))
        using (TerrainColumn saved = new(null, 0, 0)) {
            saved.SetShaftValueFast(0, 0, 321);
            writer.SaveColumnMetadata(saved);
            writer.SaveSection(Point3.Zero, new VoxelChunk(Point3.Zero, savedValue));
            writer.SaveSection(Point3.UnitY, null);
        }

        files.FailNextRead = true;
        using TerrainStore store = new(files);
        using TerrainColumn column = new(null, 0, 0) { ThreadState = TerrainColumnState.InvalidContents4 };
        TerrainColumnGeometry mesh = column.GetOrCreateGeometry();
        mesh.GeneratedContentsHashes[0] = 11;
        mesh.GeneratedContentsHashes[1] = 12;
        mesh.GeneratedContentsHashes[2] = 13;
        CountingColumnGenerator generator = new();
        TerrainUpdater updater = CreateUpdater(store, generator);

        const string hookName = nameof(ModLoader.OnTerrainContentsGenerated);
        CountingGenerationMod mod = new();
        ModsManager.ModHooks.TryGetValue(hookName, out ModsManager.ModHook previousHook);
        ModsManager.ModHook hook = new(hookName);
        hook.Add(mod);
        ModsManager.ModHooks[hookName] = hook;
        try {
            Assert.Same(files.Failure, Assert.Throws<IOException>(() => updater.UpdateChunkSingleStep(column, 0)));
            Assert.Equal(TerrainColumnState.InvalidContents4, column.ThreadState);
            Assert.Equal(1, generator.Pass4Calls);
            Assert.Equal(1, mod.Calls);
            Assert.Equal(123, column.GetShaftValueFast(0, 0));
            Assert.Equal(5L, column.GetCellValueFast(0, 0, 0));
            Assert.Equal(6L, column.GetCellValueFast(0, VoxelChunk.Size, 0));
            Assert.Equal(0u, column.RestoredSectionMask);
            Assert.Equal(0u, column.ResidentSectionMask);
            Assert.Equal(11, mesh.GeneratedContentsHashes[0]);
            Assert.False(column.HasTerrainEdits);

            updater.UpdateChunkSingleStep(column, 0);
            Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
            Assert.Equal(1, generator.Pass4Calls);
            Assert.Equal(1, mod.Calls);
            Assert.Equal(321, column.GetShaftValueFast(0, 0));
            Assert.Equal((long)savedValue.Packed, column.GetCellValueFast(0, 0, 0));
            Assert.Equal(0L, column.GetCellValueFast(0, VoxelChunk.Size, 0));
            Assert.Equal(7L, column.GetCellValueFast(0, 2 * VoxelChunk.Size, 0));
            Assert.Equal(3u, column.RestoredSectionMask);
            Assert.Equal(3u, column.ResidentSectionMask);
            Assert.True(column.HasTerrainEdits);
            Assert.Equal(0, mesh.GeneratedContentsHashes[0]);
            Assert.Equal(0, mesh.GeneratedContentsHashes[1]);
            Assert.Equal(13, mesh.GeneratedContentsHashes[2]);
        }
        finally {
            updater.Dispose();
            if (previousHook == null) {
                ModsManager.ModHooks.Remove(hookName);
            }
            else {
                ModsManager.ModHooks[hookName] = previousHook;
            }
        }
    }

    [Fact]
    public void FailedStreamReadKeepsTheOldWindowAndPublishesNoNewSections() {
        FaultingRegionFiles files = new(m_directory);
        using (TerrainStore writer = new(files)) {
            writer.SaveSection(Point3.Zero, new VoxelChunk(Point3.Zero, new VoxelValue(4095)));
            writer.SaveSection(Point3.UnitY, null);
        }

        files.FailNextRead = true;
        using TerrainStore store = new(files);
        using TerrainColumn column = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 4,
            DirtySectionMask = 4,
            RequestedSectionMask = 3
        };
        column.SetCellValueFast(0, 2 * VoxelChunk.Size, 0, 7);
        TerrainColumnGeometry mesh = column.GetOrCreateGeometry();
        mesh.GeneratedContentsHashes[0] = 11;
        CountingSectionGenerator generator = new();
        TerrainUpdater updater = CreateUpdater(store, generator);
        try {
            Assert.Same(files.Failure, Assert.Throws<IOException>(() => updater.UpdateChunkSingleStep(column, 0)));
            Assert.Equal(TerrainColumnState.NotLoaded, column.ThreadState);
            Assert.Equal(4u, column.ResidentSectionMask);
            Assert.Equal(4u, column.DirtySectionMask);
            Assert.Equal(0u, column.RestoredSectionMask);
            Assert.Equal(11, mesh.GeneratedContentsHashes[0]);
            Assert.Equal(7L, column.GetCellValueFast(0, 2 * VoxelChunk.Size, 0));
            Assert.Equal(0L, column.GetCellValueFast(0, 0, 0));
            Assert.False(store.TryLoadSection(new Point3(0, 2, 0), out _));

            updater.UpdateChunkSingleStep(column, 0);
            Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
            Assert.Equal(3u, column.ResidentSectionMask);
            Assert.Equal(3u, column.RestoredSectionMask);
            Assert.Equal(0u, column.DirtySectionMask);
            Assert.Equal(0, mesh.GeneratedContentsHashes[0]);
            Assert.Equal(4095, column.GetCellContentsFast(0, 0, 0));
            Assert.Null(column.GetStoredVoxelChunk(1));
            Assert.Null(column.GetStoredVoxelChunk(2));
            Assert.True(store.TryLoadSection(new Point3(0, 2, 0), out VoxelChunk evicted));
            Assert.Equal(7, evicted.GetCell(0).BlockId);
            Assert.Equal(0, generator.Calls);
        }
        finally {
            updater.Dispose();
        }
    }

    [Fact]
    public void FailedStreamGenerationClearsPartialSectionsBeforeRetry() {
        using TerrainStore store = new(m_directory.FullName);
        using TerrainColumn column = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 4,
            RequestedSectionMask = 3
        };
        column.SetCellValueFast(0, 2 * VoxelChunk.Size, 0, 7);
        CountingSectionGenerator generator = new() { FailNext = true };
        TerrainUpdater updater = CreateUpdater(store, generator);
        try {
            Assert.Same(generator.Failure, Assert.Throws<InvalidOperationException>(() => updater.UpdateChunkSingleStep(column, 0)));
            Assert.Equal(4u, column.ResidentSectionMask);
            Assert.Null(column.GetStoredVoxelChunk(0));
            Assert.Equal(7L, column.GetCellValueFast(0, 2 * VoxelChunk.Size, 0));

            updater.UpdateChunkSingleStep(column, 0);
            Assert.Equal(2, generator.Calls);
            Assert.Equal(3u, column.ResidentSectionMask);
            Assert.Equal(0u, column.RestoredSectionMask);
            Assert.Equal(5L, column.GetCellValueFast(0, 0, 0));
            Assert.Equal(6L, column.GetCellValueFast(0, VoxelChunk.Size, 0));
            Assert.Null(column.GetStoredVoxelChunk(2));
        }
        finally {
            updater.Dispose();
        }
    }

    [Fact]
    public void OldRegionFormatIsRejectedBeforeReadingDirectoryEntries() {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        WriteRegionDirectoryEntry(0, 0, "RGN1");

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
    }

    void WriteRegionDirectoryEntry(int offset, int size, string magic = "RGN2", string name = "Region 0,0.dat",
        byte[]? payload = null) {
        using Stream stream = File.Create(Path.Combine(m_directory.FullName, "Regions3D", name));
        using BinaryWriter writer = new(stream);
        writer.Write(Encoding.ASCII.GetBytes(magic));
        writer.Write(offset);
        writer.Write(size);
        stream.SetLength(sizeof(uint) + TerrainColumn.Size * TerrainColumn.Size * 2 * sizeof(int));
        if (payload != null) {
            stream.Position = offset;
            writer.Write("CHK3"u8);
            writer.Write(payload);
        }
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    static TerrainUpdater CreateUpdater(TerrainStore store, ITerrainContentsGenerator generator, Terrain? world = null,
        BlockRegistrySnapshot? registry = null) {
        BlockRegistryFixture.TestProject project = new(registry ?? BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        SubsystemTerrain terrain = new() { m_project = project, Terrain = world, TerrainSerializer = store };
        terrain.BindDependencies();
        typeof(SubsystemTerrain).GetProperty(nameof(SubsystemTerrain.TerrainContentsGenerator))!
            .SetValue(terrain, generator);
        return new TerrainUpdater(terrain);
    }

    sealed class TestFiles(IOException? failure = null) : IRegionFileSystem {
        public Stream? OpenExisting(string name) => failure == null ? null : throw failure;
        public Stream Create(string name) => throw new NotSupportedException();
        public IEnumerable<string> ListFiles() => [];
        public bool Exists(string name) => false;
        public void Delete(string name) { }
        public void Move(string sourceName, string destinationName) => throw new NotSupportedException();
    }

    sealed class FaultingRegionFiles(DirectoryInfo directory) : IRegionFileSystem {
        const string SecondSectionRegion = "Region 0,1,0.dat";

        public IOException Failure { get; } = new("Second section I/O failure.");
        public bool FailNextRead { get; set; }
        public bool FailNextWrite { get; set; }

        public Stream OpenExisting(string name) {
            if (name == SecondSectionRegion && FailNextRead) {
                FailNextRead = false;
                throw Failure;
            }
            string path = Path.Combine(directory.FullName, name);
            return File.Exists(path) ? File.Open(path, FileMode.Open, FileAccess.ReadWrite) : null;
        }

        public Stream Create(string name) {
            string path = Path.Combine(directory.FullName, name);
            if (name == SecondSectionRegion && FailNextWrite) {
                FailNextWrite = false;
                return new WriteFailureFile(path, Failure);
            }
            return File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite);
        }

        public IEnumerable<string> ListFiles() => directory.EnumerateFiles().Select(file => file.Name);
        public bool Exists(string name) => File.Exists(Path.Combine(directory.FullName, name));
        public void Delete(string name) => File.Delete(Path.Combine(directory.FullName, name));
        public void Move(string sourceName, string destinationName) =>
            File.Move(Path.Combine(directory.FullName, sourceName), Path.Combine(directory.FullName, destinationName));
    }

    sealed class WriteFailureFile(string path, IOException failure) : FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite) {
        public override void Write(ReadOnlySpan<byte> buffer) => throw failure;
    }

    sealed class CountingColumnGenerator : IColumnTerrainContentsGenerator {
        public int Pass4Calls { get; private set; }
        public int OceanLevel => 0;
        public Vector3 FindCoarseSpawnPosition() => default;
        public float CalculateOceanShoreDistance(float x, float z) => 0;
        public float CalculateHeight(float x, float z) => 0;
        public int CalculateTemperature(float x, float z) => 0;
        public int CalculateHumidity(float x, float z) => 0;
        public float CalculateMountainRangeFactor(float x, float z) => 0;
        public void GenerateChunkContentsPass1(TerrainColumn column) { }
        public void GenerateChunkContentsPass2(TerrainColumn column) { }
        public void GenerateChunkContentsPass3(TerrainColumn column) { }

        public void GenerateChunkContentsPass4(TerrainColumn column) {
            Pass4Calls++;
            column.SetShaftValueFast(0, 0, 123);
            column.SetCellValueFast(0, 0, 0, 5);
            column.SetCellValueFast(0, VoxelChunk.Size, 0, 6);
            column.SetCellValueFast(0, 2 * VoxelChunk.Size, 0, 7);
        }
    }

    sealed class CountingGenerationMod : ModLoader {
        public int Calls { get; private set; }

        public override void OnTerrainContentsGenerated(TerrainColumn chunk) => Calls++;
    }

    sealed class CountingSectionGenerator : ISectionTerrainContentsGenerator {
        public InvalidOperationException Failure { get; } = new("Section generation failed midway.");
        public bool FailNext { get; set; }
        public int Calls { get; private set; }
        public int OceanLevel => 0;
        public Vector3 FindCoarseSpawnPosition() => default;
        public float CalculateOceanShoreDistance(float x, float z) => 0;
        public float CalculateHeight(float x, float z) => 0;
        public int CalculateTemperature(float x, float z) => 0;
        public int CalculateHumidity(float x, float z) => 0;
        public float CalculateMountainRangeFactor(float x, float z) => 0;
        public void GenerateColumnMetadata(TerrainColumn column) { }

        public void GenerateSections(TerrainColumn column, uint sectionMask) {
            Calls++;
            Assert.Equal(3u, sectionMask);
            column.SetCellValueFast(0, 0, 0, 5);
            if (FailNext) {
                FailNext = false;
                throw Failure;
            }
            column.SetCellValueFast(0, VoxelChunk.Size, 0, 6);
        }
    }
}
