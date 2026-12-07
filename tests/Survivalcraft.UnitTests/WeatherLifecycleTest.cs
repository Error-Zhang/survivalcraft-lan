using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Engine;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class WeatherLifecycleTest {
    [Fact]
    public void WeatherStateRoundTripsThroughSavedXml() {
        SubsystemWeather source = new() {
            m_precipitationStartTime = 12.25,
            m_precipitationEndTime = 24.5,
            m_precipitationRampTime = 5.25f,
            PrecipitationIntensity = 0.625f,
            m_lightningIntensity = 0.375f,
            m_fogStartTime = 32.75,
            m_fogEndTime = 64.25,
            m_fogRampTime = 6.5f,
            FogIntensity = 0.75f,
            FogProgress = 0.25f
        };
        XElement xml = new("Subsystem");
        ValuesDictionary saved = new();
        source.Save(saved);
        saved.Save(xml);
        ValuesDictionary restored = new();
        restored.ApplyOverrides(XElement.Parse(xml.ToString()));

        Assert.Equal(source.PrecipitationIntensity, restored.GetValue<float>("WeatherIntensity"));
        Assert.False(restored.ContainsKey(nameof(SubsystemWeather.PrecipitationIntensity)));

        SubsystemWeather weather = new();
        weather.LoadWeatherState(restored);

        Assert.Equal(source.m_precipitationStartTime, weather.m_precipitationStartTime);
        Assert.Equal(source.m_precipitationEndTime, weather.m_precipitationEndTime);
        Assert.Equal(source.m_precipitationRampTime, weather.m_precipitationRampTime);
        Assert.Equal(source.PrecipitationIntensity, weather.PrecipitationIntensity);
        Assert.Equal(source.m_lightningIntensity, weather.m_lightningIntensity);
        Assert.Equal(source.m_fogStartTime, weather.m_fogStartTime);
        Assert.Equal(source.m_fogEndTime, weather.m_fogEndTime);
        Assert.Equal(source.m_fogRampTime, weather.m_fogRampTime);
        Assert.Equal(source.FogIntensity, weather.FogIntensity);
        Assert.Equal(source.FogProgress, weather.FogProgress);
    }

    [Fact]
    public void ReleasingAViewRemovesItsShaftAndDisposingClearsTheRemainingView() {
        SubsystemParticles particles = new();
        SubsystemWeather weather = new() { m_subsystemParticles = particles };
        GameWidget firstView = (GameWidget)RuntimeHelpers.GetUninitializedObject(typeof(GameWidget));
        GameWidget secondView = (GameWidget)RuntimeHelpers.GetUninitializedObject(typeof(GameWidget));
        Point2 sharedPosition = new(3, 5);
        TestShaft first = AddShaft(weather, firstView, sharedPosition);
        TestShaft second = AddShaft(weather, secondView, sharedPosition);
        weather.m_lastShaftsUpdatePositions[firstView] = new Vector2(1f, 2f);
        weather.m_lastShaftsUpdatePositions[secondView] = new Vector2(4f, 8f);

        weather.ReleaseWeatherView(firstView);

        Assert.False(weather.m_activeShafts.ContainsKey(firstView));
        Assert.False(weather.m_lastShaftsUpdatePositions.ContainsKey(firstView));
        Assert.False(particles.ContainsParticleSystem(first));
        Assert.Same(second, weather.m_activeShafts[secondView][sharedPosition]);
        Assert.Equal(new Vector2(4f, 8f), weather.m_lastShaftsUpdatePositions[secondView]);
        Assert.Same(second, Assert.Single(particles.m_particleSystems.Keys));

        weather.m_toRemove.Add(first);
        weather.Dispose();

        Assert.Empty(weather.m_activeShafts);
        Assert.Empty(weather.m_lastShaftsUpdatePositions);
        Assert.Empty(weather.m_toRemove);
        Assert.Empty(particles.m_particleSystems);
        Assert.Null(first.SubsystemParticles);
        Assert.Null(second.SubsystemParticles);
    }

    static TestShaft AddShaft(SubsystemWeather weather, GameWidget view, Point2 position) {
        TestShaft shaft = (TestShaft)RuntimeHelpers.GetUninitializedObject(typeof(TestShaft));
        shaft.m_gameWidget = view;
        shaft.Point = position;
        weather.m_activeShafts.Add(view, new Dictionary<Point2, PrecipitationShaftParticleSystem> { [position] = shaft });
        weather.m_subsystemParticles.AddParticleSystem(shaft);
        return shaft;
    }

    sealed class TestShaft() : PrecipitationShaftParticleSystem(null, null, null, default) {
        public override void GetBatchDemands(List<BatchDemandEntry> demands) { }
    }
}
