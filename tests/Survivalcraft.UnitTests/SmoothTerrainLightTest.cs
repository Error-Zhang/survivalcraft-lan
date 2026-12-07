using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class SmoothTerrainLightTest {
    [Theory]
    [InlineData(10, 10, 1)]
    [InlineData(15, 10, 2)]
    [InlineData(10, 15, 2)]
    [InlineData(15, 15, 4)]
    public void CompleteSamplesPreserveInterpolationWithOneLookupPerColumn(int x, int z, int columnCount) {
        using Fixture fixture = new();
        fixture.SetLights(x, z, lower: 4, upper: 6);
        fixture.SetLights(x + 1, z, lower: 6, upper: 10);
        fixture.SetLights(x, z + 1, lower: 8, upper: 12);
        fixture.SetLights(x + 1, z + 1, lower: 10, upper: 14);
        fixture.Terrain.Lookups = 0;

        float? light = fixture.Sample(new Vector3(x + 0.75f, 16.25f, z + 1f));

        Assert.Equal(79.9375f, light);
        Assert.Equal(columnCount, fixture.Terrain.Lookups);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(15, 10)]
    [InlineData(10, 15)]
    public void GroupedColumnsUseTheirOwnResidencyForUpperSamples(int x, int z) {
        using Fixture fixture = new();
        fixture.SetLights(x, z, lower: 4, upper: 8);
        fixture.SetLights(x + 1, z, lower: 5, upper: 9);
        fixture.SetLights(x, z + 1, lower: 6, upper: 10);
        fixture.SetLights(x + 1, z + 1, lower: 7, upper: 11);
        fixture.Terrain.GetColumnAtCoords(0, 0).ResidentSectionMask = 1;

        float expected = x == 10 && z == 10 ? 30.5f : 42.5f;
        Assert.Equal(expected, fixture.Sample(new Vector3(x + 1f, 16f, z + 1f)));
    }

    [Fact]
    public void ParkedUpperSamplesReuseTheirOwnLowerLights() {
        using Fixture fixture = new();
        fixture.SetLights(15, 15, lower: 4, upper: 0);
        fixture.SetLights(16, 15, lower: 8, upper: 0);
        fixture.SetLights(15, 16, lower: 12, upper: 0);
        fixture.SetLights(16, 16, lower: 12, upper: 14);
        fixture.Terrain.GetColumnAtCoords(0, 0).ResidentSectionMask = 1;
        fixture.Terrain.GetColumnAtCoords(1, 0).ResidentSectionMask = 1;
        fixture.Terrain.GetColumnAtCoords(0, 1).ResidentSectionMask = 1;

        Assert.Equal(85.75f, fixture.Sample(new Vector3(16f, 16f, 16f)));
    }

    [Fact]
    public void MissingRequiredLowerSampleReturnsNullEvenWhenItsUpperIsResident() {
        using Fixture fixture = new();
        fixture.SetLights(16, 16, lower: 11, upper: 15);
        fixture.Terrain.GetColumnAtCoords(1, 1).ResidentSectionMask = 2;

        Assert.Null(fixture.Sample(new Vector3(16f, 16f, 16f)));
    }

    [Theory]
    [InlineData(15.5f, 15.5f, 1)]
    [InlineData(16f, 15.5f, 2)]
    [InlineData(15.5f, 16f, 2)]
    public void AlignedSampleLooksUpEachRequiredShaftOnce(float x, float z, int lookups) {
        using Fixture fixture = new();
        fixture.SetLights(15, 15, lower: 12, upper: 0);
        fixture.SetLights(16, 15, lower: 12, upper: 0);
        fixture.SetLights(15, 16, lower: 12, upper: 0);
        fixture.Terrain.Lookups = 0;

        Assert.Equal(144f, fixture.Sample(new Vector3(x, 15.5f, z)));
        Assert.Equal(lookups, fixture.Terrain.Lookups);
    }

    [Fact]
    public void ModHookReceivesShiftedPointAndAdjustsOnlyTheLightFraction() {
        using Fixture fixture = new();
        fixture.SetLights(15, 15, lower: 5, upper: 6);
        const string hookName = "CalculateSmoothLight";
        ModsManager.ModHooks.TryGetValue(hookName, out ModsManager.ModHook previousHook);
        LightHook loader = new();
        ModsManager.ModHooks[hookName] = new ModsManager.ModHook(hookName) { Loaders = [loader] };
        try {
            Assert.Equal(27.75f, fixture.Sample(new Vector3(15.5f, 16f, 15.5f)));
            Assert.Equal(new Vector3(15f, 15.5f, 15f), loader.Point);
            Assert.Equal(0.5f, loader.Fraction);
            Assert.Equal(1, loader.Calls);
            Assert.Null(fixture.Sample(new Vector3(15.5f, -1f, 15.5f)));
            Assert.Equal(1, loader.Calls);
        }
        finally {
            if (previousHook != null) {
                ModsManager.ModHooks[hookName] = previousHook;
            }
            else {
                ModsManager.ModHooks.Remove(hookName);
            }
        }
    }

    [Theory]
    [InlineData(2147483648f, 16f, 15f)]
    [InlineData(15f, 16f, float.NaN)]
    [InlineData(15f, 256f, 15f)]
    public void UnrepresentableSamplesReturnNullWithoutLookingUpTerrain(float x, float y, float z) {
        using Fixture fixture = new();

        Assert.Null(fixture.Sample(new Vector3(x, y, z)));
        Assert.Equal(0, fixture.Terrain.Lookups);
    }

    sealed class Fixture : IDisposable {
        readonly float[] m_previousValues = (float[])LightingManager.LightIntensityByLightValue.Clone();
        readonly SubsystemTerrain m_subsystem;

        public Fixture() {
            m_subsystem = new SubsystemTerrain { Terrain = Terrain };
            for (int x = 0; x <= 1; x++) {
                for (int z = 0; z <= 1; z++) {
                    TerrainColumn column = Terrain.AllocateColumn(x, z);
                    column.State = TerrainColumnState.Valid;
                    column.UsesLocalSectionStreaming = true;
                    column.ResidentSectionMask = 3;
                }
            }
            for (int i = 0; i < LightingManager.LightIntensityByLightValue.Length; i++) {
                LightingManager.LightIntensityByLightValue[i] = i * i;
            }
        }

        public CountingTerrain Terrain { get; } = new();

        public float? Sample(Vector3 position) => LightingManager.CalculateSmoothLight(m_subsystem, position);

        public void SetLights(int x, int z, int lower, int upper) {
            Terrain.SetCellValueFast(x, 15, z, Game.Terrain.MakeBlockValue(BuiltInBlocks.Air, lower, 0));
            Terrain.SetCellValueFast(x, 16, z, Game.Terrain.MakeBlockValue(BuiltInBlocks.Air, upper, 0));
        }

        public void Dispose() {
            m_previousValues.CopyTo(LightingManager.LightIntensityByLightValue, 0);
            Terrain.Dispose();
        }
    }

    sealed class CountingTerrain : Terrain {
        public int Lookups { get; set; }

        public override TerrainColumn GetColumnAtCell(int x, int z) {
            Lookups++;
            return base.GetColumnAtCell(x, z);
        }
    }

    sealed class LightHook : ModLoader {
        public Vector3 Point { get; private set; }
        public float Fraction { get; private set; }
        public int Calls { get; private set; }

        public override void CalculateSmoothLight(SubsystemTerrain subsystemTerrain, Vector3 p, ref float fraction) {
            Point = p;
            Fraction = fraction;
            Calls++;
            fraction = 0.25f;
        }
    }
}