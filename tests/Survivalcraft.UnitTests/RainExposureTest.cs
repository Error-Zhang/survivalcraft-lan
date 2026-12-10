using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class RainExposureTest {
    [Fact]
    public void SplitScreenUsesTheLoudestListenerWithoutCountingTheSameRainTwice() {
        TestWeather weather = new() { m_subsystemAudio = new SubsystemAudio() };
        Vector3 outside = new(0.5f, 65f, 0.5f);
        Vector3 belowSurface = new(0.5f, 60f, 0.5f);
        weather.m_subsystemAudio.AddListenerPositionForTesting(outside);
        float outsideOnly = weather.CalculateStrongestRainExposure();
        Assert.Equal(1f, outsideOnly);

        weather.m_subsystemAudio.AddListenerPositionForTesting(belowSurface);
        weather.m_subsystemAudio.AddListenerPositionForTesting(outside);

        Assert.Equal(outsideOnly, weather.CalculateStrongestRainExposure());
    }

    [Fact]
    public void RainSamplingClipsTheWindowAtTheSignedWorldBoundary() {
        TestWeather weather = new() { m_subsystemAudio = new SubsystemAudio() };
        weather.m_subsystemAudio.AddListenerPositionForTesting(new Vector3(float.NaN, 65f, 0f));
        weather.m_subsystemAudio.AddListenerPositionForTesting(new Vector3(2147483648f, 65f, int.MinValue));

        Assert.Equal(0f, weather.CalculateStrongestRainExposure());
        Assert.NotEmpty(weather.SampledShafts);
        Assert.All(weather.SampledShafts, shaft => {
            Assert.InRange(shaft.X, int.MaxValue - 6, int.MaxValue);
            Assert.InRange(shaft.Y, int.MinValue, int.MinValue + 7);
        });
    }

    sealed class TestWeather : SubsystemWeather {
        public List<Point2> SampledShafts { get; } = [];

        public override PrecipitationShaftInfo GetPrecipitationShaftInfo(int x, int z) {
            SampledShafts.Add(new Point2(x, z));
            return new PrecipitationShaftInfo { Type = PrecipitationType.Rain, Intensity = x == 0 && z == 0 ? 1f : 0f, YLimit = 65 };
        }
    }
}
