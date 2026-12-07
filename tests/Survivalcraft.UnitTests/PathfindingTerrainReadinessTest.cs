using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class PathfindingTerrainReadinessTest {
    static readonly Vector3 s_boxSize = new(0.5f, 1f, 0.5f);

    [Fact]
    public void NeighborAboveResidentFloorRequiresResidentFeet() {
        using ResidentTerrain fixture = new();
        fixture.Terrain.SetCellValueFast(7, 15, 9, Terrain.MakeBlockValue(1));
        SubsystemPathfinding.World world = new() {
            SubsystemTerrain = fixture.Subsystem,
            Request = new SubsystemPathfinding.Request { BoxSize = s_boxSize }
        };
        DynamicArray<Vector3> neighbors = new();
        Vector3 start = new(6.5f, 16f, 9.5f);

        world.AddNeighbor(neighbors, start, 1, 0);
        Assert.Empty(neighbors);

        fixture.Column.ResidentSectionMask = 3;
        world.AddNeighbor(neighbors, start, 1, 0);
        Assert.Equal(new Vector3(7.5f, 16f, 9.5f), Assert.Single(neighbors));
    }

    [Fact]
    public void BodyClearanceRequiresEveryOverlappingSection() {
        using ResidentTerrain fixture = new();
        SubsystemPathfinding.World world = new() { SubsystemTerrain = fixture.Subsystem };
        BoundingBox bounds = new(new Vector3(4.25f, 15.5f, 4.25f), new Vector3(4.75f, 16.5f, 4.75f));

        Assert.True(world.IsBlocked(bounds));

        fixture.Column.ResidentSectionMask = 3;
        Assert.False(world.IsBlocked(bounds));

        fixture.Terrain.SetCellValueFast(4, 16, 4, Terrain.MakeBlockValue(1));
        Assert.True(world.IsBlocked(bounds));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SmoothingRetainsWaypointWhenObstacleOrSupportRaysReachMissingSection(int loadedSection) {
        using ResidentTerrain fixture = new();
        for (int x = 5; x <= 9; x++) {
            fixture.Terrain.SetCellValueFast(x, 15, 8, Terrain.MakeBlockValue(1));
        }
        fixture.Column.ResidentSectionMask = 1u << loadedSection;
        SubsystemPathfinding pathfinding = new() { m_subsystemTerrain = fixture.Subsystem };
        Vector3 start = new(5.5f, 16f, 8.5f);
        Vector3 waypoint = new(7.5f, 16f, 8.5f);
        Vector3 end = new(9.5f, 16f, 8.5f);
        DynamicArray<Vector3> path = new([end, waypoint, start]);

        pathfinding.SmoothPath(path, s_boxSize);
        Assert.Equal(3, path.Count);
        Assert.Equal(waypoint, path[1]);

        fixture.Column.ResidentSectionMask = 3;
        pathfinding.SmoothPath(path, s_boxSize);
        Assert.Collection(path, p => Assert.Equal(end, p), p => Assert.Equal(start, p));
    }

    sealed class NonCollidableAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class ResidentTerrain : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new NonCollidableAirBlock()), (1, new CubeBlock()));

        public ResidentTerrain() {
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Subsystem = new SubsystemTerrain { m_project = project, Terrain = Terrain };
            Subsystem.TerrainUpdater = new TerrainUpdater(Subsystem);
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = 1;
            Column.State = TerrainColumnState.Valid;
            Column.ThreadState = TerrainColumnState.Valid;
        }

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public SubsystemTerrain Subsystem { get; }

        public void Dispose() {
            Subsystem.TerrainUpdater.Dispose();
            Terrain.Dispose();
            m_registry.Dispose();
        }
    }
}