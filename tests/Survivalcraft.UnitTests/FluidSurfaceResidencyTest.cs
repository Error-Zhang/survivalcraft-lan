using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class FluidSurfaceResidencyTest {
    const int LowerY = TerrainColumn.SliceHeight - 1;
    const int UpperY = TerrainColumn.SliceHeight;
    const int X = 5;
    const int Z = 9;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingSectionAboveWaterDoesNotMarkTheSurface(bool client) {
        using Fixture fixture = new(client);
        fixture.SetWater(LowerY, level: 0);
        fixture.SetLoadedSections(1);

        Assert.Null(fixture.WaterBehavior.GetSurfaceHeight(X, LowerY, Z, out FluidBlock unknown));
        Assert.Null(unknown);

        fixture.SetWater(UpperY, level: 2);
        fixture.SetLoadedSections(3);

        AssertUpperSurface(fixture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CannotFindWaterAboveAnUnloadedStartCell(bool client) {
        using Fixture fixture = new(client);
        fixture.SetWater(UpperY, level: 2);
        fixture.SetLoadedSections(2);

        Assert.Null(fixture.WaterBehavior.GetSurfaceHeight(X, LowerY, Z, out FluidBlock unknown));
        Assert.Null(unknown);

        // 起点所在区段到达后，已确认的岸边空气仍可用于查询上方水面。
        fixture.SetLoadedSections(3);
        AssertUpperSurface(fixture);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FlowingWaterDistanceRequiresVerifiedSurface(bool client) {
        using Fixture fixture = new(client);
        fixture.SetWater(LowerY, level: 2);
        fixture.SetLoadedSections(1);
        Vector3 listener = new(X + 0.5f, LowerY + 0.25f, Z + 0.5f);

        Assert.Equal(0.75f, fixture.WaterBehavior.CalculateDistanceToFluid(listener, radius: 0, flowingFluidOnly: false));
        Assert.Null(fixture.WaterBehavior.CalculateDistanceToFluid(listener, radius: 0, flowingFluidOnly: true));

        fixture.SetLoadedSections(3);
        Assert.Equal(0.75f, fixture.WaterBehavior.CalculateDistanceToFluid(listener, radius: 0, flowingFluidOnly: true));

        fixture.SetWater(UpperY, level: 0);
        Assert.Null(fixture.WaterBehavior.CalculateDistanceToFluid(listener, radius: 0, flowingFluidOnly: true));
        Assert.Equal(0.75f, fixture.WaterBehavior.CalculateDistanceToFluid(listener, radius: 0, flowingFluidOnly: false));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SurfaceProbeDistinguishesUnknownFromVerifiedDryAir(bool client) {
        using Fixture fixture = new(client);
        Point3 start = new(X, LowerY, Z);
        fixture.SetLoadedSections(1);

        Assert.False(fixture.WaterBehavior.TryProbeSurfaceHeight(start, out FluidBlock fluid, out float? height));
        Assert.Null(fluid);
        Assert.Null(height);

        fixture.SetLoadedSections(3);
        Assert.True(fixture.WaterBehavior.TryProbeSurfaceHeight(start, out fluid, out height));
        Assert.Null(fluid);
        Assert.Null(height);
    }

    static void AssertUpperSurface(Fixture fixture) {
        float? height = fixture.WaterBehavior.GetSurfaceHeight(X, LowerY, Z, out FluidBlock surface);
        Assert.Same(fixture.Water, surface);
        Assert.True(height.HasValue);
        Assert.Equal(UpperY + 0.625f, height.Value, 4);
    }

    sealed class Fixture : IDisposable {
        const int WaterId = 1;
        readonly Func<bool> m_previousClient = NetworkManager.IsClientRunningFunc;
        readonly BlockRegistryFixture m_registry;
        readonly Terrain m_terrain = new();
        readonly TerrainColumn m_column;
        readonly bool m_client;

        public Fixture(bool client) {
            m_client = client;
            Water.m_theSameFluidsByIndex = new bool[Terrain.ContentsMask + 1];
            Water.m_theSameFluidsByIndex[WaterId] = true;
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new AirBlock()), (WaterId, Water));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            SubsystemTerrain terrain = new() { Terrain = m_terrain };
            m_column = m_terrain.AllocateColumn(0, 0);
            m_column.UsesLocalSectionStreaming = true;
            WaterBehavior = new SubsystemWaterBlockBehavior { SubsystemTerrain = terrain, FluidBlockForTesting = Water };
            project.RegisterSubsystem(WaterBehavior);
            NetworkManager.IsClientRunningFunc = () => client;
        }

        public WaterBlock Water { get; } = new();
        public SubsystemWaterBlockBehavior WaterBehavior { get; }

        public void SetWater(int y, int level) => m_terrain.SetCellValueFast(X, y, Z, Terrain.MakeBlockValue(WaterId, 0, FluidBlock.SetLevel(0, level)));

        public void SetLoadedSections(uint loaded) {
            m_column.ResidentSectionMask = m_client ? 3 : loaded;
            m_column.NetworkSectionMask = m_client ? loaded : 3;
        }

        public void Dispose() {
            NetworkManager.IsClientRunningFunc = m_previousClient;
            m_terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
