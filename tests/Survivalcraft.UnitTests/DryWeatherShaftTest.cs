using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class DryWeatherShaftTest {
    [Fact]
    public void DryViewportSkipsNewShaftsAndReleasesExistingOnesAfterTheyDrain() {
        SubsystemParticles particles = new();
        SubsystemWeather weather = new() { m_subsystemParticles = particles };
        GameWidget view = (GameWidget)RuntimeHelpers.GetUninitializedObject(typeof(GameWidget));

        Assert.False(weather.ShouldCreatePrecipitationShafts(view));
        Assert.Empty(weather.m_activeShafts);

        weather.PrecipitationIntensity = 0.5f;
        Assert.True(weather.ShouldCreatePrecipitationShafts(view));
        TestShaft shaft = (TestShaft)RuntimeHelpers.GetUninitializedObject(typeof(TestShaft));
        shaft.m_isVisible = true;
        shaft.m_particles = [new PrecipitationShaftParticleSystem.Particle { IsActive = true }];
        weather.GetActiveShafts(view).Add(Point2.Zero, shaft);
        particles.AddParticleSystem(shaft);

        weather.PrecipitationIntensity = 0f;
        Assert.False(weather.ShouldCreatePrecipitationShafts(view));
        Assert.Same(shaft, Assert.Single(particles.ParticleSystems));

        shaft.m_particles[0].IsActive = false;
        Assert.False(weather.ShouldCreatePrecipitationShafts(view));
        Assert.Empty(particles.ParticleSystems);
        Assert.Empty(weather.m_activeShafts);
    }

    sealed class TestShaft() : PrecipitationShaftParticleSystem(null, null, null, default) {
        public override void GetBatchDemands(List<BatchDemandEntry> demands) { }
    }
}
