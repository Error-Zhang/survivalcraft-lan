using System;
using System.Text.Json;

namespace Survivalcraft.Mods.Contracts.Settings;

/// <summary>
/// 解析和校验模组设置描述，不解析 CLR 类型，也不依赖具体 UI 控件。
/// </summary>
public static class ModSettingsSchemaParser {
    public static ModSettingsParseResult Parse(JsonElement settings, string packageName = null) {
        List<ModSettingPage> pages = [];
        List<ModSettingsIssue> issues = [];
        if (settings.ValueKind != JsonValueKind.Array) {
            issues.Add(new("SettingsNotArray", string.Empty, $"模组 {packageName ?? "<unknown>"} 的 Settings 必须是数组。"));
            return new(
                new(Array.AsReadOnly(pages.ToArray())),
                Array.AsReadOnly(issues.ToArray()));
        }

        HashSet<string> pageIds = new(StringComparer.Ordinal);
        int index = 0;
        foreach (JsonElement element in settings.EnumerateArray()) {
            if (ParsePage(element, $"[{index}]", issues) is { } page) {
                if (pageIds.Add(page.Id)) {
                    pages.Add(page);
                }
                else {
                    AddIssue(issues, "DuplicateId", $"[{index}].Id", $"设置页 Id '{page.Id}' 在同一层级重复。");
                }
            }
            index++;
        }
        return new(
            new(Array.AsReadOnly(pages.ToArray())),
            Array.AsReadOnly(issues.ToArray()));
    }

    static ModSettingPage ParsePage(JsonElement element, string path, List<ModSettingsIssue> issues) {
        if (element.ValueKind != JsonValueKind.Object) {
            AddIssue(issues, "PageNotObject", path, "设置页必须是对象。");
            return null;
        }
        if (IsSeparator(element)) {
            AddIssue(issues, "SeparatorAtRoot", path, "分隔符必须放在设置页的 Items 中。");
            return null;
        }
        if (!element.TryGetProperty("Items", out JsonElement items) || items.ValueKind != JsonValueKind.Array) {
            AddIssue(issues, "PageItemsMissing", path, "设置页必须包含 Items 数组。");
            return null;
        }
        string id = GetString(element, "Id");
        if (!IsValidId(id)) {
            AddIssue(issues, "PageIdInvalid", path, "设置页 Id 不能为空且不能包含 '/'.");
            return null;
        }

        List<ModSettingNode> nodes = [];
        HashSet<string> nodeIds = new(StringComparer.Ordinal);
        int index = 0;
        foreach (JsonElement child in items.EnumerateArray()) {
            if (ParseNode(child, $"{path}.Items[{index}]", issues) is { } node) {
                if (node.Id == null || nodeIds.Add(node.Id)) {
                    nodes.Add(node);
                }
                else {
                    AddIssue(issues, "DuplicateId", $"{path}.Items[{index}].Id", $"设置节点 Id '{node.Id}' 在同一层级重复。");
                }
            }
            index++;
        }
        return new(
            id,
            GetString(element, "Name"),
            GetString(element, "Title"),
            GetString(element, "Description"),
            Array.AsReadOnly(nodes.ToArray()));
    }

    static ModSettingNode ParseNode(JsonElement element, string path, List<ModSettingsIssue> issues) {
        if (element.ValueKind != JsonValueKind.Object) {
            AddIssue(issues, "NodeNotObject", path, "设置节点必须是对象。");
            return null;
        }
        if (IsSeparator(element)) {
            return new ModSettingSeparator();
        }
        if (element.TryGetProperty("Items", out _)) {
            return ParsePage(element, path, issues);
        }
        if (element.TryGetProperty("Type", out JsonElement typeElement)) {
            return ParseItem(element, typeElement, path, issues);
        }

        string id = GetString(element, "Id");
        string text = GetString(element, "Text");
        if (!IsValidId(id) && string.IsNullOrEmpty(text)) {
            AddIssue(issues, "LabelInvalid", path, "标签必须包含有效 Id 或 Text。");
            return null;
        }
        return new ModSettingLabel(IsValidId(id) ? id : null, text);
    }

    static ModSettingItem ParseItem(JsonElement element, JsonElement typeElement, string path, List<ModSettingsIssue> issues) {
        string id = GetString(element, "Id");
        if (!IsValidId(id)) {
            AddIssue(issues, "ItemIdInvalid", path, "设置项 Id 不能为空且不能包含 '/'.");
            return null;
        }
        if (typeElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(typeElement.GetString())) {
            AddIssue(issues, "ItemTypeInvalid", path, "设置项 Type 必须是非空字符串。");
            return null;
        }

        JsonElement? defaultValue = element.TryGetProperty("Default", out JsonElement defaultElement)
            ? defaultElement.Clone()
            : null;
        JsonElement? editorProperties = element.TryGetProperty("EditorProperties", out JsonElement properties)
            && properties.ValueKind == JsonValueKind.Object
            ? properties.Clone()
            : null;
        return new(
            id,
            GetString(element, "Name"),
            GetString(element, "Description"),
            typeElement.GetString(),
            defaultValue,
            GetString(element, "Editor"),
            editorProperties);
    }

    static bool IsSeparator(JsonElement element) =>
        element.TryGetProperty("Separator", out JsonElement value) && value.ValueKind == JsonValueKind.True;

    static string GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    static bool IsValidId(string id) => !string.IsNullOrWhiteSpace(id) && !id.Contains('/');

    static void AddIssue(List<ModSettingsIssue> issues, string code, string path, string message) =>
        issues.Add(new(code, path, message));
}
