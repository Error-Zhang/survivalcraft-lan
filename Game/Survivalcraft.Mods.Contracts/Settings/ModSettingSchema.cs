using System.Text.Json;

namespace Survivalcraft.Mods.Contracts.Settings;

public abstract record ModSettingNode(string Id);

public sealed record ModSettingPage(
    string Id,
    string Name,
    string Title,
    string Description,
    IReadOnlyList<ModSettingNode> Items) : ModSettingNode(Id);

public sealed record ModSettingItem(
    string Id,
    string Name,
    string Description,
    string ValueType,
    JsonElement? DefaultValue,
    string Editor,
    JsonElement? EditorProperties) : ModSettingNode(Id);

public sealed record ModSettingLabel(string Id, string Text) : ModSettingNode(Id);

public sealed record ModSettingSeparator() : ModSettingNode((string)null);

public sealed record ModSettingsDocument(IReadOnlyList<ModSettingPage> Pages);

public sealed record ModSettingsIssue(string Code, string Path, string Message);

public sealed record ModSettingsParseResult(
    ModSettingsDocument Document,
    IReadOnlyList<ModSettingsIssue> Issues) {
    public bool IsValid => Issues.Count == 0;
}

