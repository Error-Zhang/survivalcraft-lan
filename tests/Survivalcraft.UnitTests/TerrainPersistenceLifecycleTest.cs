using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainPersistenceLifecycleTest {
    [Fact]
    public void DisposingBeforeTerrainLoadCanBeRepeated() {
        SubsystemTerrain subsystem = new();
        subsystem.Dispose();
        subsystem.Dispose();
    }

    [Fact]
    public void RendererFailureStillDisposesTheStoreAndTerrainAfterTheUpdater() {
        List<string> released = [];
        InvalidOperationException failure = new("Renderer disposal failed.");
        SubsystemTerrain subsystem = CreateSubsystem(new TrackingTerrain(released));
        subsystem.TerrainUpdater = new TrackingUpdater(subsystem, released);
        subsystem.TerrainRenderer = new ThrowingRenderer(released, failure);
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => new TrackingStream(released)));
        subsystem.TerrainSerializer.SaveSection(Point3.Zero, null);

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(subsystem.Dispose));
        Assert.Equal(["updater", "renderer", "store", "terrain"], released);

        subsystem.Dispose();
        Assert.Equal(4, released.Count);
    }

    [Fact]
    public void FailedSaveReleasesTheUpdateEventAndRemovesTheTemporaryLocation() {
        IOException failure = new("Terrain write failed.");
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        SubsystemPlayers players = new() { GlobalSpawnPosition = new Vector3(8f, 24f, 8f) };
        subsystem.Project.RegisterSubsystem(players);
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => throw failure));
        TerrainColumn column = subsystem.Terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        column.DirtySectionMask = 1;
        column.SetCellValueFast(0, 0, 0, 1);

        Assert.Same(failure, Assert.Throws<IOException>(() => subsystem.Save(new ValuesDictionary())));
        TerrainUpdater.UpdateLocation location = Assert.Single(updater.PreparedLocations).Value;
        Assert.Equal(players.GlobalSpawnPosition, location.Position);
        Assert.Equal(96f, location.ContentDistance);
        Assert.Null(Assert.Single(updater.m_pendingLocations).Value);
        Assert.Equal(1u, column.DirtySectionMask);
        Assert.True(updater.UpdateEvent.WaitOne(0));
        updater.UpdateEvent.Set();
    }

    [Fact]
    public void SaveDeduplicatesPositionsInFirstOccurrenceOrder() {
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        Vector3 global = new(8f, 24f, 8f);
        Vector3 firstPlayerSpawn = new(24f, 40f, 8f);
        Vector3 secondPlayerSpawn = new(8f, 56f, 8f);
        SubsystemPlayers players = new() { GlobalSpawnPosition = global };
        players.AddPlayerDataForTesting(new PlayerData { PlayerIndex = 9, SpawnPosition = secondPlayerSpawn });
        players.AddPlayerDataForTesting(new PlayerData { PlayerIndex = 6, SpawnPosition = global });
        players.AddPlayerDataForTesting(new PlayerData { PlayerIndex = 3, SpawnPosition = firstPlayerSpawn });
        subsystem.Project.RegisterSubsystem(players);
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;

        subsystem.Save(new ValuesDictionary());

        Assert.Equal(1, updater.PreparationCount);
        Assert.Equal(new[] { global, firstPlayerSpawn, secondPlayerSpawn }, updater.PreparedLocations.Select(location => location.Value.Position));
        Assert.Equal(new[] { -1000000, -999999, -999998 }, updater.PreparedLocations.Select(location => location.Key));
        Assert.All(updater.m_pendingLocations, location => Assert.Null(location.Value));
    }

    [Fact]
    public void EmptyWorldWithNoInitializedSpawnDoesNotPrepareTemporaryTerrain() {
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        subsystem.Project.RegisterSubsystem(new SubsystemPlayers());
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;

        subsystem.Save(new ValuesDictionary());

        Assert.Equal(0, updater.PreparationCount);
        Assert.Empty(updater.m_pendingLocations);
    }

    [Fact]
    public void AutosaveWritesResidentEditsWithoutPreparingPendingDemand() {
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        subsystem.Project.RegisterSubsystem(new SubsystemPlayers { GlobalSpawnPosition = new Vector3(8f, 24f, 8f) });
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => new MemoryStream()));
        TerrainColumn edited = subsystem.Terrain.AllocateColumn(0, 0);
        edited.UsesLocalSectionStreaming = true;
        edited.ResidentSectionMask = 1;
        edited.DirtySectionMask = 1;
        long value = Terrain.MakeBlockValue(4095, 0, 123);
        edited.SetCellValueFast(1, 2, 3, value);
        TerrainColumn cold = subsystem.Terrain.AllocateColumn(1, 0);
        updater.SetUpdateLocation(8, new Vector3(24f, 24f, 8f), 32f, 32f);
        subsystem.SavePurpose = TerrainSavePurpose.Autosave;

        subsystem.Save(new ValuesDictionary());

        Assert.Equal(0, updater.PreparationCount);
        Assert.Equal(8, Assert.Single(updater.m_pendingLocations).Key);
        Assert.Equal(TerrainColumnState.NotLoaded, cold.ThreadState);
        Assert.Equal(0u, edited.DirtySectionMask);
        Assert.False(subsystem.TerrainSerializer.TryLoadSection(new Point3(1, 0, 0), out _));
        Assert.True(subsystem.TerrainSerializer.TryLoadSection(Point3.Zero, out VoxelChunk section));
        Assert.Equal((ulong)value, section.GetCell(1, 2, 3).Packed);
    }

    [Fact]
    public void AutosaveUsesDeterministicPreparationForUnreadyLegacyEdits() {
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        subsystem.Project.RegisterSubsystem(new SubsystemPlayers { GlobalSpawnPosition = new Vector3(8f, 24f, 8f) });
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;
        subsystem.TerrainSerializer = new TerrainStore(new RegionFiles(() => new MemoryStream()));
        TerrainColumn edited = subsystem.Terrain.AllocateColumn(0, 0);
        edited.State = TerrainColumnState.InvalidContents4;
        edited.ThreadState = TerrainColumnState.InvalidContents4;
        edited.ModificationCounter = 1;
        subsystem.SavePurpose = TerrainSavePurpose.Autosave;

        subsystem.Save(new ValuesDictionary());

        Assert.Equal(1, updater.PreparationCount);
        Assert.Single(updater.PreparedLocations);
        Assert.Null(Assert.Single(updater.m_pendingLocations).Value);
    }

    [Theory]
    [InlineData(nameof(ModLoader.BeforeTerrainSave), true)]
    [InlineData(nameof(ModLoader.OnTerrainContentsGenerated), true)]
    [InlineData(nameof(ModLoader.BeforeTerrainSave), false)]
    public void AutosavePreservesRegisteredTerrainHookPreparation(string hookName, bool populated) {
        using SubsystemTerrain subsystem = CreateSubsystem(new Terrain());
        subsystem.Project.RegisterSubsystem(new SubsystemPlayers { GlobalSpawnPosition = new Vector3(8f, 24f, 8f) });
        TrackingUpdater updater = new(subsystem, []);
        subsystem.TerrainUpdater = updater;
        subsystem.SavePurpose = TerrainSavePurpose.Autosave;

        TrackingSaveMod loader = new();
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previous);
        ModsManager.ModHook hook = new(hookName);
        if (populated) {
            hook.Add(loader);
        }
        ModsManager.SetHookForTesting(hookName, hook);
        try {
            subsystem.Save(new ValuesDictionary());
            Assert.Equal(populated ? 1 : 0, updater.PreparationCount);
            Assert.Equal(populated && hookName == nameof(ModLoader.BeforeTerrainSave) ? 1 : 0, loader.Calls);
        }
        finally {
            if (previous == null) {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else {
                ModsManager.SetHookForTesting(hookName, previous);
            }
        }
    }

    [Fact]
    public void ProjectSavePurposeIsRestoredAfterSuccessfulAndFailedCapture() {
        using SaveTrackingProject project = new();
        SubsystemTerrain subsystem = new();
        project.RegisterSubsystem(subsystem);

        GameManager.CaptureProjectDataForSave(project, TerrainSavePurpose.Autosave);
        Assert.Equal(TerrainSavePurpose.Autosave, project.ObservedPurpose);
        Assert.Equal(TerrainSavePurpose.Deterministic, subsystem.SavePurpose);

        project.Fail = true;
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(
            () => GameManager.CaptureProjectDataForSave(project, TerrainSavePurpose.Autosave));
        Assert.Same(project.Failure, failure);
        Assert.Equal(TerrainSavePurpose.Autosave, project.ObservedPurpose);
        Assert.Equal(TerrainSavePurpose.Deterministic, subsystem.SavePurpose);
    }

    static SubsystemTerrain CreateSubsystem(Terrain terrain) {
        BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(new SubsystemBlockBehaviors());
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        return new SubsystemTerrain { m_project = project, Terrain = terrain };
    }

    sealed class TrackingUpdater(SubsystemTerrain subsystem, List<string> released) : TerrainUpdater(subsystem) {
        public KeyValuePair<int, UpdateLocation>[] PreparedLocations { get; private set; } = [];
        public int PreparationCount { get; private set; }

        public override void UpdateFullySynchronously() {
            Assert.True(UpdateEvent.WaitOne(0));
            UpdateEvent.Set();
            PreparationCount++;
            PreparedLocations = m_pendingLocations
                .Where(location => location.Value.HasValue)
                .OrderBy(location => location.Key)
                .Select(location => new KeyValuePair<int, UpdateLocation>(location.Key, location.Value.Value))
                .ToArray();
        }

        public override void Dispose() {
            released.Add("updater");
            base.Dispose();
        }
    }

    sealed class TrackingSaveMod : ModLoader {
        public int Calls { get; private set; }
        public override void BeforeTerrainSave(SubsystemTerrain subsystemTerrain) => Calls++;
    }

    sealed class SaveTrackingProject : Project {
        public TerrainSavePurpose ObservedPurpose { get; private set; }
        public InvalidOperationException Failure { get; } = new("Project capture failed.");
        public bool Fail { get; set; }

        public override ProjectData Save() {
            ObservedPurpose = FindSubsystem<SubsystemTerrain>(true).SavePurpose;
            return Fail ? throw Failure : new ProjectData();
        }
    }

    sealed class ThrowingRenderer(List<string> released, InvalidOperationException failure) : TerrainRenderer {
        public override void Dispose() {
            released.Add("renderer");
            throw failure;
        }
    }

    sealed class TrackingTerrain(List<string> released) : Terrain {
        public override void Dispose() {
            released.Add("terrain");
            base.Dispose();
        }
    }

    sealed class TrackingStream(List<string> released) : MemoryStream {
        protected override void Dispose(bool disposing) {
            if (disposing) {
                released.Add("store");
            }
            base.Dispose(disposing);
        }
    }

    sealed class RegionFiles(Func<Stream> create) : IRegionFileSystem {
        public Stream OpenExisting(string name) => null;
        public Stream Create(string name) => create();
        public IEnumerable<string> ListFiles() => [];
        public bool Exists(string name) => false;
        public void Delete(string name) { }
        public void Move(string sourceName, string destinationName) => throw new NotSupportedException();
    }
}
