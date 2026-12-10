using System.Reflection;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModAssemblyRegistryBoundaryTest
{
    [Fact]
    public void LoadedAssemblyRegistryDoesNotExposeMutation()
    {
        IDictionary<string, Assembly> registry = Assert.IsAssignableFrom<IDictionary<string, Assembly>>(ModsManager.Dlls);

        Assert.Throws<NotSupportedException>(() => registry.Add(
            "ModAssemblyRegistryBoundaryTest",
            typeof(ModAssemblyRegistryBoundaryTest).Assembly));
    }
}
