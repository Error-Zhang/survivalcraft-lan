using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModLoaderRegistryBoundaryTest
{
    [Fact]
    public void ModLoaderRegistryExposesReadOnlyLoaderView()
    {
        ModLoader loader = new TestLoader();
        IList<ModLoader> registry = Assert.IsAssignableFrom<IList<ModLoader>>(ModsManager.ModLoaders);

        Assert.DoesNotContain(loader, ModsManager.ModLoaders);
        Assert.Throws<NotSupportedException>(() => registry.Add(loader));
    }

    sealed class TestLoader : ModLoader
    {
    }
}
