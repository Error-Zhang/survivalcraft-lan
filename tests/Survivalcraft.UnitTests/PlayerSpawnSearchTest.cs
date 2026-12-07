using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class PlayerSpawnSearchTest {
    [Fact]
    public void SearchPrefersKnownHeadroomAcrossSectionBoundary() {
        using SpawnTerrain fixture = new();
        fixture.Terrain.SetCellValueFast(8, 14, 8, Terrain.MakeBlockValue(1));
        fixture.Terrain.SetCellValueFast(9, 13, 8, Terrain.MakeBlockValue(1));
        Vector3 desired = new(8.2f, 15.1f, 8.2f);

        Assert.Equal(float.NegativeInfinity, fixture.Player.ScoreNoIntroSpawnPosition(desired, 8, 15, 8));
        Assert.Equal(new Vector3(9.5f, 14.01f, 8.5f), fixture.Player.FindNoIntroSpawnPosition(desired, respawn: false));

        fixture.Column.ResidentSectionMask = 3;
        Assert.Equal(new Vector3(8.5f, 15.01f, 8.5f), fixture.Player.FindNoIntroSpawnPosition(desired, respawn: false));
    }

    [Fact]
    public void NoResidentCandidateKeepsRequestedRespawnPosition() {
        using SpawnTerrain fixture = new();
        Vector3 desired = new(8.25f, 40.5f, 8.75f);

        Assert.Equal(desired, fixture.Player.FindNoIntroSpawnPosition(desired, respawn: true));
    }

    [Fact]
    public void IntroRejectsUnknownHeadroomAndRetainsCoarseSpawnOnTimeout() {
        using SpawnTerrain fixture = new();
        fixture.Terrain.SetCellValueFast(8, 15, 8, Terrain.MakeBlockValue(1));
        fixture.Player.SpawnPosition = new Vector3(8.25f, 40f, 8.75f);

        Assert.Equal(float.NegativeInfinity, fixture.Player.ScoreIntroSpawnPosition(fixture.Player.SpawnPosition.XZ, 8, 8));
        Assert.Equal(fixture.Player.SpawnPosition, fixture.Player.FindIntroSpawnPosition(fixture.Player.SpawnPosition.XZ));
    }

    [Fact]
    public void StarterBoatRequiresWaterBeforeSolidGroundAndNoMissingSection() {
        using SpawnTerrain fixture = new();
        Point3 point = new(8, 16, 8);
        Assert.False(fixture.Player.CheckIsPointInWater(new Point3(8, 15, 8)));

        fixture.Terrain.SetCellValueFast(8, 14, 8, Terrain.MakeBlockValue(2));
        Assert.False(fixture.Player.CheckIsPointInWater(point));
        fixture.Column.ResidentSectionMask = 3;
        Assert.True(fixture.Player.CheckIsPointInWater(point));

        fixture.Terrain.SetCellValueFast(8, 15, 8, Terrain.MakeBlockValue(1));
        Assert.False(fixture.Player.CheckIsPointInWater(point));
    }

    [Fact]
    public void SearchClipsWorldEdgesAndKeepsOriginalCandidateOrder() {
        using Terrain terrain = new();
        BoundaryProbe player = new() { m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain } };
        Vector3 desired = new(int.MaxValue, 40f, int.MinValue);

        player.FindIntroSpawnPosition(desired.XZ);
        Assert.Equal(16 * 16, player.IntroCandidates.Count);
        Assert.Equal(new Point2(int.MaxValue - 30, int.MinValue), player.IntroCandidates[0]);
        Assert.Equal(new Point2(int.MaxValue - 30, int.MinValue + 2), player.IntroCandidates[1]);
        Assert.Equal(new Point2(int.MaxValue, int.MinValue + 30), player.IntroCandidates[^1]);
        Assert.All(player.IntroCandidates, candidate => {
            Assert.InRange(candidate.X, int.MaxValue - 30, int.MaxValue);
            Assert.InRange(candidate.Y, int.MinValue, int.MinValue + 30);
        });

        player.FindNoIntroSpawnPosition(desired, respawn: false);
        Assert.Equal(9 * 17 * 9, player.OtherCandidates.Count);
        Assert.Equal(new Point3(int.MaxValue - 8, 32, int.MinValue), player.OtherCandidates[0]);
        Assert.Equal(new Point3(int.MaxValue - 8, 32, int.MinValue + 1), player.OtherCandidates[1]);
        Assert.Equal(new Point3(int.MaxValue, 48, int.MinValue + 8), player.OtherCandidates[^1]);
        Assert.All(player.OtherCandidates, candidate => {
            Assert.InRange(candidate.X, int.MaxValue - 8, int.MaxValue);
            Assert.InRange(candidate.Z, int.MinValue, int.MinValue + 8);
        });
    }

    sealed class BoundaryProbe : PlayerData {
        public List<Point2> IntroCandidates { get; } = [];
        public List<Point3> OtherCandidates { get; } = [];

        public override float ScoreIntroSpawnPosition(Vector2 desiredSpawnPosition, int x, int z) {
            IntroCandidates.Add(new Point2(x, z));
            return 0f;
        }

        public override float ScoreNoIntroSpawnPosition(Vector3 desiredSpawnPosition, int x, int y, int z) {
            OtherCandidates.Add(new Point3(x, y, z));
            return 0f;
        }
    }

    sealed class OpenAir : AirBlock {
        public override bool IsCollidable_(long value) => false;
        public override bool IsTransparent_(long value) => true;
    }

    sealed class SolidGround : CubeBlock {
        public override bool IsCollidable_(long value) => true;
        public override bool IsTransparent_(long value) => false;
    }

    sealed class OpenWater : WaterBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class SpawnTerrain : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new OpenAir()), (1, new SolidGround()), (2, new OpenWater()));
        readonly TerrainUpdater m_updater;

        public SpawnTerrain() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain terrain = new() { m_project = project, Terrain = Terrain };
            m_updater = new TerrainUpdater(terrain);
            terrain.TerrainUpdater = m_updater;
            Player = new PlayerData { m_subsystemTerrain = terrain, SubsystemPlayers = new SubsystemPlayers() };
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = 1;
            Column.State = TerrainColumnState.Valid;
            Column.ThreadState = TerrainColumnState.Valid;
        }

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public PlayerData Player { get; }

        public void Dispose() {
            m_updater.Dispose();
            Terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
