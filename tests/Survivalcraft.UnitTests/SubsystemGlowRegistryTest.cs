using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemGlowRegistryTest
{
    [Fact]
    public void GlowPointsUseExplicitRegistrationEntrypoints()
    {
        SubsystemGlow glow = new();

        GlowPoint point = glow.AddGlowPoint();

        Assert.Equal(1, glow.GlowPointCount);

        glow.RemoveGlowPoint(point);

        Assert.Equal(0, glow.GlowPointCount);
    }
}
