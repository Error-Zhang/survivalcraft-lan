using System.Text.Json;
using Survivalcraft.Mods.Contracts.Settings;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModSettingsSchemaParserTest {
    [Fact]
    public void ParsesConfigurationWithoutResolvingRuntimeTypes() {
        using JsonDocument document = JsonDocument.Parse("""
            [{"Id":"Gameplay","Items":[{"Id":"KeepInventory","Type":"System.Boolean","Default":true,"Widget":"BoolButtonSettingWidget"}]}]
            """);

        ModSettingsParseResult result = ModSettingsSchemaParser.Parse(document.RootElement, "example.mod");

        Assert.True(result.IsValid);
        ModSettingItem item = Assert.IsType<ModSettingItem>(Assert.Single(Assert.IsType<ModSettingPage>(result.Document.Pages[0]).Items));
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
}
