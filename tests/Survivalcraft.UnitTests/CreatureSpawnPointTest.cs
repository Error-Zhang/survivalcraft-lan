using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class CreatureSpawnPointTest {
    const int MinChunk = int.MinValue >> TerrainColumn.SizeBits;
    const int MaxChunk = int.MaxValue >> TerrainColumn.SizeBits;

    [Theory]
    [InlineData(SpawnLocationType.Surface, 15, 1)]
    [InlineData(SpawnLocationType.Cave, 16, 1)]
    [InlineData(SpawnLocationType.Cave, 16, 2)]
    [InlineData(SpawnLocationType.Water, 14, 1)]
    public void CandidatesRequireTheResidentFoundationBodyAndHead(SpawnLocationType location, int y, int residentMask) {
        using SpawnFixture fixture = new();
        Point3 point = new(5, y, 6);
        if (location == SpawnLocationType.Water) {
            fixture.Terrain.SetCellValueFast(point, Terrain.MakeBlockValue(2));
        }
        else {
            fixture.Terrain.SetCellValueFast(point.X, y - 1, point.Z, Terrain.MakeBlockValue(1));
            if (location == SpawnLocationType.Surface) {
                fixture.Terrain.SetCellValueFast(point, Terrain.MakeBlockValue(BuiltInBlocks.Air, 12, 0));
            }
        }

        fixture.Column.ResidentSectionMask = (uint)residentMask;
        Assert.False(fixture.Spawn.TestSpawnPoint(point, location));
        Assert.Null(fixture.Spawn.ProcessSpawnPoint(point, location));

        fixture.Column.ResidentSectionMask = 3;
        Assert.True(fixture.Spawn.TestSpawnPoint(point, location));
        Assert.Equal(point, fixture.Spawn.ProcessSpawnPoint(point, location));
    }

    [Fact]
    public void SearchVisitsTheCenterOnceAndTriesHigherPointsFirstAtEachDistance() {
        using SpawnFixture fixture = new();
        SamplingSpawn spawn = new() { m_subsystemTerrain = fixture.Spawn.m_subsystemTerrain };
        Point3 point = new(1, 64, 1);

        Assert.Null(spawn.ProcessSpawnPoint(point, SpawnLocationType.Cave));
        Assert.Equal(1, fixture.Terrain.ColumnLookups);
        Assert.Equal(Enumerable.Range(1, 29).SelectMany(i => new[] { 64 + i, 64 - i }).Prepend(64), spawn.Samples);
    }

    [Theory]
    [InlineData(MaxChunk, MinChunk)]
    [InlineData(MinChunk, MaxChunk)]
    public void ValidEdgeChunksGeneratePointsWithinTheirSignedBounds(int chunkX, int chunkZ) {
        RecordingSpawn spawn = new();
        spawn.GetRandomChunkSpawnPoint(new SpawnChunk { Point = new Point2(chunkX, chunkZ) }, SpawnLocationType.Cave);

        Assert.Equal(5, spawn.Points.Count);
        Assert.All(spawn.Points, p => Assert.Equal(new Point2(chunkX, chunkZ), Terrain.ToChunk(p.X, p.Z)));
    }

    [Theory]
    [InlineData(MaxChunk + 1, 0)]
    [InlineData(0, MinChunk - 1)]
    public void OutOfWorldChunksDoNotWrapToTheOtherEdge(int chunkX, int chunkZ) {
        RecordingSpawn spawn = new();

        Assert.Null(spawn.GetRandomChunkSpawnPoint(new SpawnChunk { Point = new Point2(chunkX, chunkZ) }, SpawnLocationType.Cave));
        Assert.Empty(spawn.Points);
    }

    [Theory]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(int.MaxValue, int.MinValue)]
    public void GroupOffsetsNearWorldEdgesRemainOnTheOriginalSide(int x, int z) {
        RecordingSpawn spawn = new() { m_random = new Game.Random(71983) };
        SubsystemCreatureSpawn.CreatureType type = new("test", SpawnLocationType.Cave, false, false);
        spawn.SpawnCreatures(type, "test", new Point3(x, 64, z), 1);

        Assert.InRange(spawn.Points.Count, 2, 49);
        Assert.All(spawn.Points, point => {
            Assert.InRange((long)point.X - x, -8L, 8L);
            Assert.InRange((long)point.Z - z, -8L, 8L);
        });
    }

    sealed class SamplingSpawn : SubsystemCreatureSpawn {
        public List<int> Samples { get; } = [];

        protected override bool IsSpawnPointSuitable(Point3 point, SpawnLocationType location, long foundation, long body, long head) {
            Samples.Add(point.Y);
            return false;
        }
    }

    sealed class RecordingSpawn : SubsystemCreatureSpawn {
        public List<Point3> Points { get; } = [];

        public override Point3? ProcessSpawnPoint(Point3 spawnPoint, SpawnLocationType spawnLocationType) {
            Points.Add(spawnPoint);
            return null;
        }
    }

    sealed class CountingTerrain : Terrain {
        public int ColumnLookups { get; private set; }

        public override TerrainColumn GetColumnAtCell(int x, int z) {
            ColumnLookups++;
            return base.GetColumnAtCell(x, z);
        }
    }

    sealed class NonCollidableAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class SpawnFixture : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new NonCollidableAirBlock()), (1, new CubeBlock()), (2, new WaterBlock()));

        public SpawnFixture() {
            Column = Terrain.AllocateColumn(0, 0);
            Column.State = TerrainColumnState.Valid;
            Column.UsesLocalSectionStreaming = true;
            Column.ResidentSectionMask = (1u << TerrainColumn.SlicesCount) - 1;

            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            SubsystemTerrain subsystem = new() { Terrain = Terrain };
            project.RegisterSubsystem(subsystem);
            subsystem.BindDependencies();
            Spawn = new SubsystemCreatureSpawn { m_subsystemTerrain = subsystem, m_subsystemSky = new SubsystemSky { SkyLightValue = 15 } };
        }

        public CountingTerrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public SubsystemCreatureSpawn Spawn { get; }

        public void Dispose() {
            Terrain.Dispose();
            m_registry.Dispose();
        }
    }
}