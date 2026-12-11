using System.Xml.Linq;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModSettingsRuntimeTest
{
    [Fact]
    public void PersistenceRoundTripKeepsRelativePathAndValue()
    {
        RuntimeModSettingItem item = new() {
            Id = "Limit",
            Type = typeof(int),
            Default = 7,
            CachedPath = "example.mod/Gameplay/Limit"
        };
        Dictionary<string, RuntimeModSettingItem> items = new(StringComparer.Ordinal) {
            [item.CachedPath] = item
        };
        XElement mod = new("Mod");

        ModSettingsPersistence.WriteValues("example.mod", items, _ => 42, mod);

        Dictionary<string, string> persisted = ModSettingsPersistence.ReadValues(mod);
        Assert.Equal("42", persisted["Gameplay/Limit"]);
        Assert.True(ModSettingsPersistence.TryConvert(persisted["Gameplay/Limit"], typeof(int), out object value, out Exception error));
        Assert.Null(error);
        Assert.Equal(42, value);
    }

    [Fact]
    public void ValueStoreReplacesExistingValue()
    {
        ModSettingsValueStore store = new();
        store.Set("example.mod/Gameplay/Limit", 7);
        store.Set("example.mod/Gameplay/Limit", 9);

        Assert.True(store.TryGetValue("example.mod/Gameplay/Limit", out object value));
        Assert.Equal(9, value);
    }

    [Fact]
    public void RuntimeStateIndexesSettingsWithoutCreatingUi()
    {
        RuntimeModSettingItem item = new() {
            Id = "Limit",
            Type = typeof(int),
            Default = 7
        };
        RuntimeModSettingPage page = new() {
            Id = "Gameplay",
            Items = [item]
        };
        ModSettingsRuntimeState state = new();

        state.Register("example.mod", [page], new XElement("Mod"));

        Assert.True(state.TryGetValue("example.mod/Gameplay/Limit", out object value));
        Assert.Equal(7, Assert.IsType<int>(value));
        Assert.Same(item, state.FindItem("example.mod", ["Gameplay", "Limit"]));
        Assert.Equal("example.mod/Gameplay/Limit", item.CachedPath);
    }

    [Fact]
    public void RuntimePageCopiesItemsAtRegistrationBoundary()
    {
        List<RuntimeModSettingElement> source = [];
        RuntimeModSettingPage page = new() {
            Id = "Gameplay",
            Items = source
        };

        source.Add(new RuntimeModSettingSeparator());

        Assert.Empty(page.Items);
    }

    [Fact]
    public void ReRegisteringPackageRemovesStaleSettings()
    {
        ModSettingsRuntimeState state = new();
        RuntimeModSettingPage firstPage = new() {
            Id = "Gameplay",
            Items = [new RuntimeModSettingItem { Id = "Limit", Type = typeof(int), Default = 7 }]
        };
        RuntimeModSettingPage secondPage = new() {
            Id = "Gameplay",
            Items = [new RuntimeModSettingItem { Id = "Enabled", Type = typeof(bool), Default = true }]
        };

        state.Register("example.mod", [firstPage], new XElement("Mod"));
        state.Register("example.mod", [secondPage], new XElement("Mod"));

        Assert.False(state.TryGetValue("example.mod/Gameplay/Limit", out _));
        Assert.True(state.TryGetValue("example.mod/Gameplay/Enabled", out object value));
        Assert.True(Assert.IsType<bool>(value));
        Assert.Null(state.FindItem("example.mod", ["Gameplay", "Limit"]));
    }
}
