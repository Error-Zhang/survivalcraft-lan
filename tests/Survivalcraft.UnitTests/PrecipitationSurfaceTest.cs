using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PrecipitationSurfaceTest {
    const int Solid = 1821;
    const int Transparent = 1822;
    const int PartialHeight = 1823;

    [Theory]
    [InlineData(PrecipitationType.Rain)]
    [InlineData(PrecipitationType.Snow)]
    public void ImpactUsesResidentWorldBlocksAndClearsStaleCollision(PrecipitationType type) {
        using Terrain world = new();
        TerrainColumn column = world.AllocateColumn(-1, 2);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1u << 1;
        column.SetCellValueFast(15, 16, 2, Terrain.MakeBlockValue(Solid, 6, 13));
        PrecipitationShaftParticleSystem shaft = CreateShaft(world, type);
        PrecipitationShaftParticleSystem.Particle particle = shaft.m_particles[0];

        shaft.SampleImpactSurface(17);
        shaft.RaycastParticle(particle);
        Assert.Equal(17f, particle.YLimit);
        Assert.True(particle.GenerateSplash);

        column.ResidentSectionMask = 0;
        shaft.SampleImpactSurface(17);
        Assert.Equal(0f, particle.YLimit);
        Assert.False(particle.GenerateSplash);
        shaft.RaycastParticle(particle);
        Assert.Equal(0f, particle.YLimit);
        Assert.Equal(0, shaft.m_topmostValue);
    }

    [Fact]
    public void TransparentTopRequiresKnownLowerCellOnlyWhenItsShapeIsMissed() {
        using Terrain world = new();
        TerrainColumn column = world.AllocateColumn(-1, 2);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1u << 1;
        column.SetCellValueFast(15, 15, 2, Solid);
        column.SetCellValueFast(15, 16, 2, Transparent);
        PrecipitationShaftParticleSystem shaft = CreateShaft(world, PrecipitationType.Rain);
        PrecipitationShaftParticleSystem.Particle particle = shaft.m_particles[0];

        shaft.SampleImpactSurface(17);
        shaft.RaycastParticle(particle);
        Assert.Equal(0f, particle.YLimit);
        Assert.False(particle.GenerateSplash);
        Assert.Equal(0, shaft.m_topmostBelowValue);

        column.ResidentSectionMask |= 1;
        shaft.SampleImpactSurface(17);
        shaft.RaycastParticle(particle);
        Assert.Equal(16f, particle.YLimit);
        Assert.True(particle.GenerateSplash);

        column.ResidentSectionMask = 1u << 1;
        column.SetCellValueFast(15, 16, 2, PartialHeight);
        shaft.SampleImpactSurface(17);
        shaft.RaycastParticle(particle);
        Assert.Equal(16.5f, particle.YLimit);
        Assert.True(particle.GenerateSplash);
    }

    [Fact]
    public void SplashAppearanceUsesTheSuppliedBlockForTheSamePackedId() {
        RainSplashParticleSystem rain = (RainSplashParticleSystem)RuntimeHelpers.GetUninitializedObject(typeof(RainSplashParticleSystem));
        rain.m_particles = [new(), new()];
        rain.m_random = new Game.Random(77);
        SnowSplashParticleSystem snow = (SnowSplashParticleSystem)RuntimeHelpers.GetUninitializedObject(typeof(SnowSplashParticleSystem));
        snow.m_particles = [new(), new()];
        snow.m_random = new Game.Random(77);
        Block water = new WaterBlock();
        Block solid = new CollidableBlock();

        rain.AddSplash(water, Solid, Vector3.Zero, Color.White);
        rain.AddSplash(solid, Solid, Vector3.Zero, Color.White);
        snow.AddSplash(water, Solid, Vector3.Zero, Vector2.One, Color.White, 0);
        snow.AddSplash(solid, Solid, Vector3.Zero, Vector2.One, Color.White, 0);

        Assert.Equal(ParticleBillboardingMode.Horizontal, rain.Particles[0].BillboardingMode);
        Assert.Equal(0.05f, rain.Particles[0].Position.Y);
        Assert.Equal(ParticleBillboardingMode.Camera, rain.Particles[1].BillboardingMode);
        Assert.InRange(snow.Particles[0].TimeToLive, 0.2f, 0.3f);
        Assert.InRange(snow.Particles[1].TimeToLive, 0.8f, 1.2f);
    }

    static PrecipitationShaftParticleSystem CreateShaft(Terrain world, PrecipitationType type) {
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks.SetItem(Solid, new CubeBlock())
            .SetItem(Transparent, new TransparentBlock([]))
            .SetItem(PartialHeight, new TransparentBlock([new BoundingBox(Vector3.Zero, new Vector3(1, 0.5f, 1))])),
            empty.FluidBlocks, FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes, empty.BuiltIn);
        BlockRegistryFixture.TestProject project = new(registry);
        SubsystemTerrain terrain = new() { m_project = project, Terrain = world };
        terrain.BindDependencies();
        PrecipitationShaftParticleSystem shaft = (PrecipitationShaftParticleSystem)RuntimeHelpers.GetUninitializedObject(typeof(PrecipitationShaftParticleSystem));
        shaft.Point = new Point2(-1, 34);
        shaft.m_subsystemWeather = new SubsystemWeather { SubsystemTerrain = terrain };
        shaft.m_precipitationType = type;
        shaft.m_particles = [new() { Position = new Vector3(-0.5f, 17f, 34.5f) }];
        return shaft;
    }

    sealed class TransparentBlock(BoundingBox[] bounds) : CubeBlock {
        public override bool IsTransparent_(long value) => true;
        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => bounds;
    }

    sealed class CollidableBlock : CubeBlock {
        public override bool IsCollidable_(long value) => true;
    }
}
