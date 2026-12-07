using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class TerrainShaftHeightTest {
    const int SolidBlockId = 1;
    const int LocalX = 3;
    const int LocalZ = 5;

    [Fact]
    public void TopWaitsForParkedIntermediateSectionWhenThePreviousTopIsAir() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 65);
        column.ResidentSectionMask = (1u << 1) | (1u << 4);
        column.SetCellValueFast(LocalX, 20, LocalZ, SolidBlockId);
        VoxelChunk buried = new(new Point3(column.Coords.X, 2, column.Coords.Y));
        buried.SetCell(LocalX, 8, LocalZ, new VoxelValue(SolidBlockId));
        VoxelSectionArchive archive = new(column.Coords, 0, TerrainColumn.SlicesCount);
        archive.Park(2, buried, new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);
        column.ParkedSections = archive;

        fixture.Recalculate();

        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(2));

        Assert.True(archive.TryRestore(2, out VoxelChunk restored));
        column.WriteGeneratedSection(restored);
        archive.Release(2);
        column.ResidentSectionMask |= (1u << 2) | (1u << 3);
        fixture.Recalculate();

        Assert.Equal(40, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(3));
        Assert.Null(column.GetStoredVoxelChunk(4));
    }

    [Fact]
    public void TopMovesDownToParkedBlocksOutsideTheEntireResidentWindow() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 241);
        column.ResidentSectionMask = 0b111111u << 10;
        VoxelSectionArchive archive = new(column.Coords, 0, TerrainColumn.SlicesCount);
        byte[] scratch = new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
        VoxelChunk buried = new(new Point3(column.Coords.X, 2, column.Coords.Y));
        buried.SetCell(LocalX, 8, LocalZ, new VoxelValue(SolidBlockId));
        const int unknownSection = 4;
        for (int section = 0; section < 10; section++) {
            if (section != unknownSection) {
                archive.Park(section, section == 2 ? buried : null, scratch);
            }
        }
        column.ParkedSections = archive;

        fixture.Recalculate();
        Assert.Equal(241, column.GetTopHeightFast(LocalX, LocalZ));

        archive.Park(unknownSection, null, scratch);
        fixture.Recalculate();

        Assert.Equal(40, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Equal(0b111111u << 10, column.ResidentSectionMask);
        Assert.Null(column.GetStoredVoxelChunk(2));
        Assert.True(archive.TryRestore(2, out VoxelChunk restored));
        Assert.Equal(new VoxelValue(SolidBlockId), restored.GetCell(LocalX, 8, LocalZ));
    }

    [Fact]
    public void EmptyShaftResetsOnlyAfterTheColumnBottomIsConfirmed() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 65);
        column.SetTemperatureFast(LocalX, LocalZ, 7);
        column.ResidentSectionMask = 0b11110;

        fixture.Recalculate();
        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));

        column.ResidentSectionMask |= 1;
        fixture.Recalculate();

        Assert.Equal(0, column.GetTopHeightFast(LocalX, LocalZ));
        Assert.Equal(7, column.GetTemperatureFast(LocalX, LocalZ));
        Assert.Null(column.GetStoredVoxelChunk(0));
    }

    [Fact]
    public void ResidentBlockAboveThePreviousTopRaisesItAcrossAGap() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        column.SetTopHeightFast(LocalX, LocalZ, 20);
        column.ResidentSectionMask = 1u << 4;
        column.SetCellValueFast(LocalX, 65, LocalZ, SolidBlockId);

        fixture.Recalculate();

        Assert.Equal(65, column.GetTopHeightFast(LocalX, LocalZ));
    }

    [Fact]
    public void AboveTopEditSurvivesParkingAndReloadBeforeLightingRuns() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        const int height = 65;
        const uint lowerSection = 1u << 1;
        column.SetTopHeightFast(LocalX, LocalZ, 20);
        column.SetTemperatureFast(LocalX, LocalZ, 7);
        column.ResidentSectionMask = lowerSection | (1u << 4);
        column.RequestedSectionMask = lowerSection;
        column.ParkedSections = new VoxelSectionArchive(column.Coords, 0, TerrainColumn.SlicesCount);
        DirectoryInfo directory = Directory.CreateTempSubdirectory("scdev-shaft-eviction-");
        try {
            using TerrainStore store = new(directory.FullName);
            fixture.Subsystem.TerrainSerializer = store;

            fixture.PlaceBlock(height);
            fixture.Updater.UpdateChunkSingleStep(column, 0);

            Assert.Equal(TerrainColumnState.InvalidLight, column.ThreadState);
            Assert.Equal(lowerSection, column.ResidentSectionMask);
            Assert.Null(column.GetStoredVoxelChunk(4));
            Assert.Equal(height, column.GetTopHeightFast(LocalX, LocalZ));
            using TerrainColumn reloaded = new(null, column.Coords.X, column.Coords.Y);
            Assert.True(store.LoadChunkData(reloaded));
            Assert.Equal(height, reloaded.GetTopHeightFast(LocalX, LocalZ));
            Assert.Equal(SolidBlockId, reloaded.GetCellContentsFast(LocalX, height, LocalZ));
            Assert.Equal(7, reloaded.GetTemperatureFast(LocalX, LocalZ));
        }
        finally {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AboveTopEditIsPublishedAfterShaftsBecomeReady() {
        using LightingFixture fixture = new();
        TerrainColumn column = fixture.Column;
        const int height = 65;
        const int playerIndex = 1;
        Point3 coordinates = new(column.Coords.X, 4, column.Coords.Y);
        column.SetTopHeightFast(LocalX, LocalZ, 20);
        column.ResidentSectionMask = 1u << 4;
        column.State = column.ThreadState = TerrainColumnState.Valid;
        Span<int> shafts = stackalloc int[TerrainColumn.Size * TerrainColumn.Size];
        Assert.True(fixture.Updater.TryCreateNetworkSectionSnapshot(coordinates, out _, shafts));
        fixture.Updater.SetPlayerChunkSyncLocation(playerIndex, ((Vector3)coordinates + new Vector3(0.5f)) * VoxelChunk.Size, 30f);
        fixture.Updater.MarkNetworkSectionsSent(playerIndex, [coordinates]);
        MethodInfo send = typeof(TerrainUpdater).GetMethod("SendNetworkShaftChanges", BindingFlags.Instance | BindingFlags.NonPublic)!;
        const string hookName = nameof(ModLoader.OnNetworkTerrainSyncShafts);
        ModsManager.ModHooks.TryGetValue(hookName, out ModsManager.ModHook previousHook);
        Func<bool> previousServer = NetworkManager.IsServerRunningFunc;
        RecordingShaftsMod mod = new();
        ModsManager.ModHook hook = new(hookName);
        hook.Add(mod);
        try {
            NetworkManager.IsServerRunningFunc = static () => true;
            ModsManager.ModHooks[hookName] = hook;

            fixture.PlaceBlock(height);
            send.Invoke(fixture.Updater, null);
            Assert.Empty(mod.Changes);

            column.ThreadState = TerrainColumnState.InvalidLight;
            column.WasDowngraded = false;
            fixture.Updater.UpdateChunkSingleStep(column, 0);
            send.Invoke(fixture.Updater, null);
            TerrainShaftChange change = Assert.Single(mod.Changes);
            Assert.Equal(column.Coords, change.Column);
            Assert.Equal(LocalX + LocalZ * TerrainColumn.Size, change.Index);
            Assert.Equal(height, Terrain.ExtractTopHeight(change.Value));
        }
        finally {
            NetworkManager.IsServerRunningFunc = previousServer;
            if (previousHook == null) {
                ModsManager.ModHooks.Remove(hookName);
            }
            else {
                ModsManager.ModHooks[hookName] = previousHook;
            }
        }
    }

    sealed class RecordingShaftsMod : ModLoader {
        public List<TerrainShaftChange> Changes { get; } = [];

        public override void OnNetworkTerrainSyncShafts(TerrainUpdater updater, int playerIndex, IReadOnlyList<TerrainShaftChange> changes) =>
            Changes.AddRange(changes);
    }

    sealed class LightingFixture : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new AirBlock()),
            (SolidBlockId, new CubeBlock()));
        readonly Terrain m_terrain = new();

        public LightingFixture() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            SubsystemBlockBehaviors behaviors = new() { m_blockBehaviorsByContents = [[], []] };
            project.RegisterSubsystem(behaviors);
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Subsystem = new() { m_project = project, Terrain = m_terrain, m_subsystemBlockBehaviors = behaviors };
            Subsystem.BindDependencies();
            Updater = new TerrainUpdater(Subsystem);
            Subsystem.TerrainUpdater = Updater;
            Column = m_terrain.AllocateColumn(-1, -2);
            Column.UsesLocalSectionStreaming = true;
        }

        public TerrainColumn Column { get; }
        public TerrainUpdater Updater { get; }
        public SubsystemTerrain Subsystem { get; }

        public void PlaceBlock(int height) => Subsystem.ChangeCell(Column.Origin.X + LocalX, height, Column.Origin.Y + LocalZ, SolidBlockId);

        public void Recalculate() => Updater.GenerateChunkSunLightAndHeight(Column, 0);

        public void Dispose() {
            Updater.Dispose();
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
