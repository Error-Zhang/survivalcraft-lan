using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class WeatherSectionReadinessTest {
    private const int Stone = 300;
    private const int Water = 301;
    private const int Ice = 302;
    private const int Snow = 303;

    [Fact]
    public void SnowWaitsForResidentSurfaceAndAirAboveIt() {
        using Fixture fixture = new(new Point3(4, 15, 4));
        Point3 above = fixture.Surface + Point3.UnitY;
        fixture.SetCell(fixture.Surface, Stone);
        fixture.Column.ResidentSectionMask = 2;
        fixture.Update();
        Assert.Empty(fixture.Changes);

        fixture.Column.ResidentSectionMask = 1;
        fixture.Update();
        Assert.Empty(fixture.Changes);

        fixture.Column.ResidentSectionMask = 3;
        fixture.SetCell(above, Stone);
        fixture.Update();
        Assert.Empty(fixture.Changes);

        fixture.SetCell(above, BuiltInBlocks.Air);
        fixture.Update();
        Assert.Equal(above, Assert.Single(fixture.Changes));
        Assert.Equal(Snow, fixture.Terrain.GetCellContents(above));
    }

    [Fact]
    public void FreezingWaitsForResidentShoreSupportAcrossTheColumnBoundary() {
        using Fixture fixture = new(new Point3(15, 10, 4));
        TerrainColumn shoreColumn = fixture.Terrain.AllocateColumn(1, 0);
        shoreColumn.UsesLocalSectionStreaming = true;
        fixture.Column.ResidentSectionMask = 1;
        fixture.SetCell(fixture.Surface, Water);
        Point3 shore = fixture.Surface + Point3.UnitX;
        fixture.SetCell(shore, Stone);

        fixture.Update();
        Assert.Empty(fixture.Changes);
        Assert.Equal(Water, fixture.Terrain.GetCellContents(fixture.Surface));

        shoreColumn.ResidentSectionMask = 1;
        fixture.Update();
        Assert.Equal(fixture.Surface, Assert.Single(fixture.Changes));
        Assert.Equal(Ice, fixture.Terrain.GetCellContents(fixture.Surface));
    }

    [Fact]
    public void ThawStopsAtMissingSectionAndContinuesAfterLoadingIt() {
        using Fixture fixture = new(new Point3(4, 16, 4), PrecipitationType.Rain);
        Point3 below = fixture.Surface - Point3.UnitY;
        fixture.Column.ResidentSectionMask = 2;
        fixture.SetCell(fixture.Surface, Snow);
        fixture.SetCell(below, Ice);

        fixture.Update();
        Assert.Equal(fixture.Surface, Assert.Single(fixture.Changes));
        Assert.Equal(Ice, fixture.Terrain.GetCellContents(below));

        fixture.Column.ResidentSectionMask = 3;
        fixture.Column.SetTopHeightFast(below.X, below.Z, below.Y);
        fixture.Update();
        Assert.Equal(new[] { fixture.Surface, below }, fixture.Changes);
        Assert.Equal(BuiltInBlocks.Air, fixture.Terrain.GetCellContents(below));
    }

    [Fact]
    public void NetworkClientDoesNotApplyTerrainWeatherToResidentSections() {
        using Fixture fixture = new(new Point3(4, 10, 4));
        fixture.Column.NetworkSectionMask = 1;
        fixture.SetCell(fixture.Surface, Stone);
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = static () => true;
            fixture.Update();
            Assert.Empty(fixture.Changes);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    private sealed class Fixture : IDisposable {
        private readonly TerrainUpdater m_updater;
        private readonly TestWeather m_weather;
        private readonly TestTerrain m_terrain;

        public Fixture(Point3 surface, PrecipitationType precipitation = PrecipitationType.Snow) {
            Surface = surface;
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Column.SetTopHeightFast(surface.X, surface.Z, surface.Y);

            BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
            WaterBlock water = new();
            BlockRegistrySnapshot registry = new(
                empty.Blocks.SetItem(Stone, new TestStoneBlock()).SetItem(Water, water),
                empty.FluidBlocks.SetItem(Water, water),
                FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
                FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
                new BuiltInBlocks.Indices(new MaterialIds { ["water"] = Water, ["ice"] = Ice, ["snow"] = Snow }));
            BlockRegistryFixture.TestProject project = new(registry);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            m_terrain = new TestTerrain { Terrain = Terrain, m_project = project };
            m_terrain.BindDependencies();
            typeof(SubsystemTerrain).GetProperty(nameof(SubsystemTerrain.TerrainContentsGenerator))!.SetValue(m_terrain, new NearShoreTerrain());
            m_updater = new TerrainUpdater(m_terrain);
            m_terrain.TerrainUpdater = m_updater;
            m_weather = new TestWeather(precipitation) {
                SubsystemTerrain = m_terrain,
                m_shuffledOrder = [surface.X + (surface.Z << TerrainColumn.SizeBits)]
            };
        }

        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }
        public Point3 Surface { get; }
        public List<Point3> Changes => m_terrain.Changes;

        public void Update() => m_weather.FreezeThawAndDepositSnow(Column, 1f, 1f, forceDepositSnow: true);
        public void SetCell(Point3 cell, int contents) => Terrain.SetCellValueFast(cell.X, cell.Y, cell.Z, Terrain.MakeBlockValue(contents));

        public void Dispose() {
            m_updater.Dispose();
            Terrain.Dispose();
        }
    }

    private sealed class TestTerrain : SubsystemTerrain {
        public List<Point3> Changes { get; } = [];

        public override bool TryChangeCell(Point3 position, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null,
            bool fromNetwork = false, long? expectedValue = null) {
            long current = Terrain.GetCellValue(position);
            if (Terrain.ReplaceLight(current, 0) == Terrain.ReplaceLight(value, 0)
                || expectedValue is long expected && Terrain.ReplaceLight(expected, 0) != Terrain.ReplaceLight(current, 0)) {
                return false;
            }
            Changes.Add(position);
            Terrain.SetCellValueFast(position, value);
            return true;
        }

        public override bool TryDestroyCell(int toolLevel, Point3 cell, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null, long? expectedValue = null) =>
            TryChangeCell(cell, newValue, movingBlock: movingBlock, expectedValue: expectedValue);
    }

    private sealed class TestWeather(PrecipitationType precipitation) : SubsystemWeather {
        public override PrecipitationShaftInfo GetPrecipitationShaftInfo(int x, int z) => new() { Type = precipitation };
    }

    private sealed class TestStoneBlock : CubeBlock {
        public override bool IsNonAttachable(long value) => false;
    }

    private sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }

    private sealed class NearShoreTerrain : ITerrainContentsGenerator {
        public int OceanLevel => 64;
        public Vector3 FindCoarseSpawnPosition() => Vector3.Zero;
        public float CalculateOceanShoreDistance(float x, float z) => 0;
        public float CalculateHeight(float x, float z) => throw new NotSupportedException();
        public int CalculateTemperature(float x, float z) => throw new NotSupportedException();
        public int CalculateHumidity(float x, float z) => throw new NotSupportedException();
        public float CalculateMountainRangeFactor(float x, float z) => throw new NotSupportedException();
    }
}
