using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModHookBoundaryTest
{
    [Fact]
    public void HookRegistryExposesReadOnlyLoaderSnapshot()
    {
        const string hookName = "ModHookBoundaryTest";
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previous);
        ModsManager.ModHook hook = new(hookName, [new TestLoader()]);
        ModsManager.SetHookForTesting(hookName, hook);

        try
        {
            Assert.True(ModsManager.TryGetHook(hookName, out ModsManager.ModHook registered));
            Assert.Same(hook, registered);
            Assert.True(((IList<ModLoader>)registered.Loaders).IsReadOnly);
            Assert.Single(registered.Loaders);
        }
        finally
        {
            if (previous == null)
            {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else
            {
                ModsManager.SetHookForTesting(hookName, previous);
            }
        }
    }

    sealed class TestLoader : ModLoader
    {
    }
}
