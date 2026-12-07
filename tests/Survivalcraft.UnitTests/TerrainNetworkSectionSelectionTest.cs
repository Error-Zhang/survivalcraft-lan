using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainNetworkSectionSelectionTest {
    const int PlayerIndex = 4;
    const int SectionY = 5;
    static readonly Vector3 s_center = new(8f, 88f, 8f);

    [Fact]
    public void ReadyFartherSectionProgressesDespiteDozensOfUnavailableNearerRequests() {
        using Fixture fixture = new();
        fixture.Updater.SetPlayerChunkSyncLocation(PlayerIndex, s_center, 128f);
        Point3 ready = new(5, SectionY, 0);
        Point3 unresident = new(1, SectionY, 0);
        fixture.AllocateReadyColumn(ready.X, SectionY);
        fixture.AllocateReadyColumn(unresident.X, 15);
        int closer = 0;
        foreach (Point3 coordinates in new VoxelStreamingWindow(s_center, 128f, 80f).EnumerateChunks(Terrain.WorldHeight, includeContainingColumn: false)) {
            Vector3 center = ((Vector3)coordinates + new Vector3(0.5f)) * VoxelChunk.Size;
            if (Vector3.DistanceSquared(s_center, center) < 80f * 80f
                && fixture.Updater.GetPlayerSectionSyncStatus(PlayerIndex, coordinates).Pending) {
                closer++;
            }
        }
        Assert.True(closer > 48);

        fixture.Mod.Accept = false;
        fixture.Updater.DispatchRequestedNetworkSections();
        Assert.Equal(ready, Assert.Single(Assert.Single(fixture.Mod.Batches)));
        Assert.Equal((true, false), fixture.Updater.GetPlayerSectionSyncStatus(PlayerIndex, ready));
        Assert.Equal((true, false), fixture.Updater.GetPlayerSectionSyncStatus(PlayerIndex, unresident));

        fixture.Mod.Accept = true;
        fixture.Updater.DispatchRequestedNetworkSections();
        fixture.Updater.DispatchRequestedNetworkSections();
        Assert.Equal(2, fixture.Mod.Batches.Count);
        Assert.Equal(ready, Assert.Single(fixture.Mod.Batches[1]));
        Assert.Equal((false, true), fixture.Updater.GetPlayerSectionSyncStatus(PlayerIndex, ready));
    }

    [Fact]
    public void DispatchSelectsClosest48OfMoreReadySectionsAndDoesNotRepeatThem() {
        using Fixture fixture = new();
        for (int x = 60; x >= 1; x--) {
            fixture.AllocateReadyColumn(x, SectionY);
        }
        fixture.Updater.SetPlayerChunkSyncLocation(PlayerIndex, s_center, 1024f);

        fixture.Updater.DispatchRequestedNetworkSections();
        fixture.Updater.DispatchRequestedNetworkSections();
        fixture.Updater.DispatchRequestedNetworkSections();

        Assert.Equal(2, fixture.Mod.Batches.Count);
        Assert.Equal(Enumerable.Range(1, 48).Select(x => new Point3(x, SectionY, 0)), fixture.Mod.Batches[0]);
        Assert.Equal(Enumerable.Range(49, 12).Select(x => new Point3(x, SectionY, 0)), fixture.Mod.Batches[1]);
    }

    sealed class RecordingMod : ModLoader {
        public List<Point3[]> Batches { get; } = [];
        public bool Accept { get; set; } = true;

        public override void OnNetworkTerrainSyncSections(TerrainUpdater updater, int playerIndex, IReadOnlyList<Point3> coordinates) {
            Batches.Add([.. coordinates]);
            if (Accept) {
                updater.MarkNetworkSectionsSent(playerIndex, coordinates);
            }
        }
    }

    sealed class Fixture : IDisposable {
        const string HookName = nameof(ModLoader.OnNetworkTerrainSyncSections);
        readonly Terrain m_terrain = new();
        readonly ModsManager.ModHook m_previousHook;

        public Fixture() {
            Project project = new();
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Updater = new(new SubsystemTerrain { m_project = project, Terrain = m_terrain });
            ModsManager.ModHooks.TryGetValue(HookName, out m_previousHook);
            ModsManager.ModHook hook = new(HookName);
            hook.Add(Mod);
            ModsManager.ModHooks[HookName] = hook;
        }

        public TerrainUpdater Updater { get; }
        public RecordingMod Mod { get; } = new();

        public void AllocateReadyColumn(int x, int sectionY) {
            TerrainColumn column = m_terrain.AllocateColumn(x, 0);
            column.UsesLocalSectionStreaming = true;
            column.ResidentSectionMask = 1u << sectionY;
            column.ThreadState = TerrainColumnState.InvalidVertices1;
        }

        public void Dispose() {
            if (m_previousHook == null) {
                ModsManager.ModHooks.Remove(HookName);
            }
            else {
                ModsManager.ModHooks[HookName] = m_previousHook;
            }
            Updater.Dispose();
            m_terrain.Dispose();
        }
    }
}
