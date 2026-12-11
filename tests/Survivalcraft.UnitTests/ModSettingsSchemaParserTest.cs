using System.Text.Json;
using Game;
using ContractModSettingItem = Survivalcraft.Mods.Contracts.Settings.ModSettingItem;
using ContractModSettingPage = Survivalcraft.Mods.Contracts.Settings.ModSettingPage;
using Survivalcraft.Mods.Contracts.Settings;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModSettingsSchemaParserTest {
    [Fact]
    public void ParsesConfigurationWithoutResolvingRuntimeTypes() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Gameplay","Items":[{"Id":"KeepInventory","Type":"System.Boolean","Default":true,"Editor":"boolean"}]}]
            """);

        ModSettingsParseResult result = ModSettingsSchemaParser.Parse(document.RootElement, "example.mod");

        Assert.True(result.IsValid);
        ContractModSettingItem item = Assert.IsType<ContractModSettingItem>(Assert.Single(Assert.IsType<ContractModSettingPage>(result.Document.Pages[0]).Items));
        Assert.Equal("System.Boolean", item.ValueType);
        Assert.True(item.DefaultValue?.GetBoolean());
    }

    [Fact]
    public void ReportsInvalidIdsAndShapes() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Bad/Page","Items":[]},{"Items":{}}]
            """);

        ModSettingsParseResult result = ModSettingsSchemaParser.Parse(document.RootElement, "example.mod");

        Assert.False(result.IsValid);
        Assert.Contains(result.Issues, issue => issue.Code == "PageIdInvalid");
        Assert.Contains(result.Issues, issue => issue.Code == "PageItemsMissing");
    }

    [Fact]
    public void ResolvesEditorsByCapabilityName() {
        Assert.Equal(ModSettingEditorRegistry.Boolean, ModSettingsParser.GetDefaultEditorName(typeof(bool)));
        const string capability = "test-editor-capability";
        ModSettingEditorRegistry.Register(capability, static () => null);
        Assert.True(ModSettingEditorRegistry.IsRegistered(capability));
        Assert.Null(ModSettingEditorRegistry.Create(capability));
    }

    [Fact]
    public void ConvertsContractNodesToClientRuntimeDescriptors() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Gameplay","Items":[{"Id":"KeepInventory","Type":"System.Boolean","Default":true}]}]
            """);

        List<RuntimeModSettingPage> pages = ModSettingsParser.ParseSettings(document.RootElement, "example.mod");

        RuntimeModSettingPage page = Assert.Single(pages);
        RuntimeModSettingItem item = Assert.IsType<RuntimeModSettingItem>(Assert.Single(page.Items));
        Assert.Equal(typeof(bool), item.Type);
        Assert.Equal("boolean", item.EditorName);
    }

    [Fact]
    public void SkipsItemsWhoseRuntimeTypeCannotBeResolved() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Gameplay","Items":[{"Id":"Unknown","Type":"Missing.ModType"}]}]
            """);

        List<RuntimeModSettingPage> pages = ModSettingsParser.ParseSettings(document.RootElement, "example.mod");

        RuntimeModSettingPage page = Assert.Single(pages);
        Assert.Empty(page.Items);
    }

    [Fact]
    public void ParserReturnsReadOnlyContractSnapshots() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Gameplay","Items":[{"Id":"KeepInventory","Type":"System.Boolean"}]}]
            """);

        ModSettingsParseResult result = ModSettingsSchemaParser.Parse(document.RootElement, "example.mod");
        IList<ModSettingPage> pages = Assert.IsAssignableFrom<IList<ModSettingPage>>(result.Document.Pages);

        Assert.Throws<NotSupportedException>(() => pages.Add(new ModSettingPage(
            "Other", string.Empty, string.Empty, string.Empty, [])));
    }
}
