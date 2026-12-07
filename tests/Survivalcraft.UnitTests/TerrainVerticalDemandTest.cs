using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainVerticalDemandTest {
    [Fact]
    public void AllocationAndSchedulingIgnoreLocationsThatMissTheWorld() {
        using DemandFixture fixture = new();
        TerrainUpdater updater = fixture.Updater;
        TerrainUpdater.UpdateLocation nearby = Location(8f, 40f, 1f, 1f);
        TerrainUpdater.UpdateLocation farAbove = Location(168f, 512f, 8f, 8f);
        TerrainUpdater.UpdateLocation farBelow = Location(-152f, -256f, 8f, 8f);
        Assert.True(updater.AllocateAndFreeChunks([nearby, farAbove, farBelow]));

        TerrainColumn inside = Assert.Single(fixture.World.AllocatedColumns);
        Assert.Equal(Point2.Zero, inside.Coords);
        Assert.NotEqual(0u, inside.RequestedSectionMask);
        Assert.False(TerrainUpdater.IsChunkInRange(new Point2(10, 0), in farAbove));
        Assert.False(TerrainUpdater.IsChunkInRange(new Point2(-10, 0), in farBelow));

        using TerrainColumn retainedAbove = new(null, 10, 0) { ThreadState = TerrainColumnState.InvalidContents1 };
        inside.ThreadState = TerrainColumnState.Valid;
        updater.m_updateParameters.Chunks = [inside, retainedAbove];
        updater.UpdateLocations[0] = nearby;
        updater.UpdateLocations[1] = farAbove;
        Assert.Null(updater.ScheduleTerrainUpdate(out _));
        Assert.Null(updater.FindBestChunkToUpdate(out _));

        Assert.True(updater.AllocateAndFreeChunks([farAbove, farBelow]));
        Assert.Empty(fixture.World.AllocatedColumns);
    }

    [Fact]
    public void ContentOnlyOverlapDoesNotScheduleMeshing() {
        using DemandFixture fixture = new();
        TerrainUpdater updater = fixture.Updater;
        TerrainUpdater.UpdateLocation location = Location(8f, 280f, 1f, 12f);
        Assert.True(updater.AllocateAndFreeChunks([location]));
        TerrainColumn column = Assert.Single(fixture.World.AllocatedColumns);
        Assert.NotEqual(0u, column.RequestedSectionMask);
        Assert.Equal(0u, column.VisibleSectionMask);

        updater.m_updateParameters.Chunks = [column];
        updater.UpdateLocations[0] = location;
        Assert.Same(column, updater.ScheduleTerrainUpdate(out TerrainColumnState desired));
        Assert.Equal(TerrainColumnState.InvalidVertices1, desired);
        column.ThreadState = TerrainColumnState.InvalidVertices1;
        Assert.Null(updater.ScheduleTerrainUpdate(out _));
        Assert.Null(updater.FindBestChunkToUpdate(out _));
    }

    [Fact]
    public void DelayedAltitudeSnapshotsUseTheLatestHeightAcrossTheOverlapBoundary() {
        using DemandFixture fixture = new(client: true);
        TerrainUpdater updater = fixture.Updater;
        Vector3 overlap = new(8f, 294.5f, 8f);
        Vector3 noOverlap = new(8f, 295f, 8f);
        updater.SetUpdateLocation(0, overlap, 23f, 23f);
        updater.UpdateFullySynchronously();
        Assert.NotEmpty(fixture.World.AllocatedColumns);

        updater.SetUpdateLocation(0, noOverlap, 23f, 23f);
        updater.SetUpdateLocation(0, overlap, 23f, 23f);
        updater.UpdateFullySynchronously();
        Assert.Equal(overlap, updater.UpdateLocations[0].Position);
        Assert.NotEmpty(fixture.World.AllocatedColumns);

        updater.SetUpdateLocation(0, noOverlap, 23f, 23f);
        updater.UpdateFullySynchronously();
        Assert.Equal(noOverlap, updater.UpdateLocations[0].Position);
        Assert.Empty(fixture.World.AllocatedColumns);
        Assert.Equal(1f, updater.GetUpdateProgress(0, 23f, 23f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProgressUsesEachPlayersPendingHeightAndChecksItsResidentAndVisibleBands(bool client) {
        using DemandFixture fixture = new(client);
        TerrainUpdater updater = fixture.Updater;
        TerrainColumn column = fixture.World.AllocateColumn(-1, 0);
        column.UsesLocalSectionStreaming = !client;
        column.State = TerrainColumnState.Valid;
        column.VisibleSectionMask = 0b111u << 1;
        column.ResidentSectionMask = 0b11111u;
        column.NetworkSectionMask = 0b11111u;
        TerrainUpdater.UpdateLocation lower = Location(-7.5f, 40f, 16f, 16f);
        updater.UpdateLocations[0] = lower;
        updater.UpdateLocations[1] = lower;
        Assert.Equal(1f, updater.GetUpdateProgress(0, 16f, 16f));

        updater.SetUpdateLocation(0, new Vector3(-7.5f, 104f, 8f), 16f, 16f);

        Assert.Equal(0f, updater.GetUpdateProgress(0, 16f, 16f));
        Assert.Equal(1f, updater.GetUpdateProgress(1, 16f, 16f));
        column.ResidentSectionMask |= 0b11111u << 4;
        column.NetworkSectionMask |= 0b11111u << 4;
        Assert.Equal(0f, updater.GetUpdateProgress(0, 16f, 16f));

        column.State = TerrainColumnState.InvalidLight;
        Assert.Equal(1f, updater.GetUpdateProgress(0, 0f, 16f));
        column.VisibleSectionMask |= 0b111u << 5;
        Assert.Equal(0f, updater.GetUpdateProgress(0, 16f, 16f));
        column.State = TerrainColumnState.Valid;
        Assert.Equal(1f, updater.GetUpdateProgress(0, 16f, 16f));
    }

    [Theory]
    [InlineData(int.MinValue + 128)]
    [InlineData(int.MaxValue - 255)]
    public void ProgressUsesSignedColumnCentersAtLargeWorldCoordinates(int boundaryX) {
        using DemandFixture fixture = new();
        TerrainUpdater updater = fixture.Updater;
        int rightX = boundaryX >> VoxelChunk.SizeBits;
        TerrainColumn left = fixture.World.AllocateColumn(rightX - 1, 0);
        left.State = TerrainColumnState.InvalidLight;
        updater.UpdateLocations[0] = Location(boundaryX, 40f, 0f, 17f);

        Assert.Equal(0.5f, updater.GetUpdateProgress(0, 0f, 17f));
    }

    [Fact]
    public void AModCanKeepTheColumnObjectWhileExpiredSectionsAreParked() {
        using DemandFixture fixture = new();
        TerrainUpdater updater = fixture.Updater;
        TerrainColumn column = fixture.World.AllocateColumn(0, 0);
        const uint section = 1u << 1;
        column.UsesLocalSectionStreaming = true;
        column.RequestedSectionMask = section;
        column.VisibleSectionMask = section;
        column.ResidentSectionMask = section;
        column.ParkedSections = new VoxelSectionArchive(column.Coords, 0, TerrainColumn.SlicesCount);
        column.SetCellValueFast(0, VoxelChunk.Size, 0, 1);

        const string hookName = nameof(ModLoader.ToFreeChunks);
        ModsManager.ModHooks.TryGetValue(hookName, out ModsManager.ModHook previous);
        ModsManager.ModHook hook = new(hookName);
        hook.Add(new RetainColumnMod());
        ModsManager.ModHooks[hookName] = hook;
        try {
            Assert.False(updater.AllocateAndFreeChunks([Location(8f, 512f, 1f, 1f)]));
        }
        finally {
            if (previous == null) {
                ModsManager.ModHooks.Remove(hookName);
            }
            else {
                ModsManager.ModHooks[hookName] = previous;
            }
        }

        Assert.Same(column, Assert.Single(fixture.World.AllocatedColumns));
        Assert.Equal(0u, column.RequestedSectionMask);
        Assert.Equal(0u, column.VisibleSectionMask);
        Assert.Equal(0u, column.ResidentSectionMask);
        Assert.Null(column.GetStoredVoxelChunk(1));
        Assert.True(column.ParkedSections.TryRestore(1, out VoxelChunk restored));
        Assert.Equal(1, restored.GetCell(0).BlockId);
    }

    static TerrainUpdater.UpdateLocation Location(float x, float y, float visibility, float content) => new() {
        Position = new Vector3(x, y, 8f),
        VisibilityDistance = visibility,
        ContentDistance = content
    };

    sealed class RetainColumnMod : ModLoader {
        public override void ToFreeChunks(TerrainUpdater terrainUpdater, TerrainColumn chunk, out bool keepWorking) => keepWorking = true;
    }

    sealed class DemandFixture : IDisposable {
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-demand-height-");
        readonly TerrainStore m_store;

        public DemandFixture(bool client = false) {
            m_store = new TerrainStore(m_directory.FullName);
            BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain terrain = new() { m_project = project, Terrain = World, TerrainSerializer = m_store };
            Updater = new TerrainUpdater(terrain);
            NetworkManager.IsClientRunningFunc = () => client;
        }

        public Terrain World { get; } = new();
        public TerrainUpdater Updater { get; }

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            Updater.Dispose();
            World.Dispose();
            m_store.Dispose();
            m_directory.Delete(recursive: true);
        }
    }
}
