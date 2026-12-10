using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModCatalogBoundaryTest
{
    [Fact]
    public void ModCatalogViewsDoNotExposeListMutation()
    {
        object all = ModsManager.ModListAll;
        object active = ModsManager.ModList;
        Assert.False(all is IList<ModEntity>);
        Assert.False(active is IList<ModEntity>);
    }
}
