using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class SubsystemSkyRegistryTest
{
    [Fact]
    public void SkyDomeRegistryExposesCountWithoutMutableDictionary()
    {
        SubsystemSky sky = new();

        Assert.Equal(0, sky.SkyDomeCount);
    }
}
