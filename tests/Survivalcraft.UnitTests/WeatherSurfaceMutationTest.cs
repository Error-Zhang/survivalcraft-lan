using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class WeatherSurfaceMutationTest {
    const int Stone = 300;
    const int Water = 301;
    const int Ice = 302;
    const int Snow = 303;
    static readonly Point3 s_surface = new(4, TerrainColumn.SliceHeight, 4);

    [Fact]
    public void RejectedSnowRemovalStopsThawBeforeReachingIce() {
        using Fixture fixture = new(PrecipitationType.Rain);
        Point3 below = s_surface - Point3.UnitY;
        long snow = Terrain.MakeBlockValue(Snow, 9, 17);
        long ice = Terrain.MakeBlockValue(Ice, 4, 23);
        fixture.Terrain.SetCellValueFast(s_surface, snow);
        fixture.Terrain.SetCellValueFast(below, ice);
        fixture.Recording.RejectedRemoval = s_surface;

        fixture.Update();

        Assert.Equal((s_surface, (long?)snow), Assert.Single(fixture.Recording.Removals));
        Assert.Equal(snow, fixture.Terrain.GetCellValue(s_surface));
        Assert.Equal(ice, fixture.Terrain.GetCellValue(below));

        fixture.Recording.Removals.Clear();
        fixture.Recording.RejectedRemoval = null;
        fixture.Update();

        Assert.Equal(new[] { (s_surface, (long?)snow), (below, (long?)ice) }, fixture.Recording.Removals);
        Assert.Equal(0L, fixture.Terrain.GetCellValue(s_surface));
        Assert.Equal(0L, fixture.Terrain.GetCellValue(below));
    }

    [Fact]
    public void SnowDepositUsesTheAirCellItReadAsTheExpectedValue() {
        using Fixture fixture = new(PrecipitationType.Snow);
        Point3 above = s_surface + Point3.UnitY;
        long air = Terrain.MakeBlockValue(BuiltInBlocks.Air, 11, 0x2ABCD);
        long snow = Terrain.MakeBlockValue(Snow);
        fixture.Terrain.SetCellValueFast(s_surface, Terrain.MakeBlockValue(Stone));
        fixture.Terrain.SetCellValueFast(above, air);

        fixture.Update();

        Assert.Equal((above, snow, (long?)air), Assert.Single(fixture.Recording.Changes));
        Assert.Equal(snow, fixture.Terrain.GetCellValue(above));
    }

    sealed class Fixture : IDisposable {
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly TerrainColumn m_column;
        readonly TerrainUpdater m_updater;
        readonly TestWeather m_weather;

        public Fixture(PrecipitationType precipitation) {
            m_column = Terrain.AllocateColumn(0, 0);
            m_column.UsesLocalSectionStreaming = true;
            m_column.ResidentSectionMask = 3;
            m_column.SetTopHeightFast(s_surface.X, s_surface.Z, s_surface.Y);

            BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
            BlockRegistrySnapshot registry = new(empty.Blocks.SetItem(Stone, new SnowSupport()), empty.FluidBlocks,
                FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
                FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
                new BuiltInBlocks.Indices(new MaterialIds { ["water"] = Water, ["ice"] = Ice, ["snow"] = Snow }));
            BlockRegistryFixture.TestProject project = new(registry);
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            Recording = new RecordingTerrain { Terrain = Terrain };
            project.RegisterSubsystem(Recording);
            Recording.BindDependencies();
            m_updater = new TerrainUpdater(Recording);
            Recording.TerrainUpdater = m_updater;
            m_weather = new TestWeather(precipitation) {
                SubsystemTerrain = Recording,
                m_shuffledOrder = [s_surface.X + (s_surface.Z << TerrainColumn.SizeBits)]
            };
            NetworkManager.IsClientRunningFunc = static () => false;
        }

        public Terrain Terrain { get; } = new();
        public RecordingTerrain Recording { get; }

        public void Update() => m_weather.FreezeThawAndDepositSnow(m_column, 1f, 1f, forceDepositSnow: true);

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            m_updater.Dispose();
            Terrain.Dispose();
        }
    }

    sealed class RecordingTerrain : SubsystemTerrain {
        public Point3? RejectedRemoval { get; set; }
        public List<(Point3 Cell, long? Expected)> Removals { get; } = [];
        public List<(Point3 Cell, long Value, long? Expected)> Changes { get; } = [];

        public override bool TryDestroyCell(int toolLevel, Point3 cell, long newValue, bool noDrop, bool noParticleSystem,
            MovingBlock movingBlock = null, long? expectedValue = null) {
            Removals.Add((cell, expectedValue));
            if (RejectedRemoval == cell || expectedValue != Terrain.GetCellValue(cell)) {
                return false;
            }
            Terrain.SetCellValueFast(cell, newValue);
            return true;
        }

        public override bool TryChangeCell(Point3 position, long value, bool updateModificationCounter = true, MovingBlock movingBlock = null,
            bool fromNetwork = false, long? expectedValue = null) {
            Changes.Add((position, value, expectedValue));
            if (expectedValue != Terrain.GetCellValue(position)) {
                return false;
            }
            Terrain.SetCellValueFast(position, value);
            return true;
        }
    }

    sealed class TestWeather(PrecipitationType precipitation) : SubsystemWeather {
        public override PrecipitationShaftInfo GetPrecipitationShaftInfo(int x, int z) => new() { Type = precipitation };
    }

    sealed class SnowSupport : CubeBlock {
        public override bool IsNonAttachable(long value) => false;
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => this.GetValueOrDefault(id);
    }
}
