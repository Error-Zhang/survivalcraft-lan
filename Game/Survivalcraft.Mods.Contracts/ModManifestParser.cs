using System.Text.Json;

namespace Survivalcraft.Mods.Contracts;

/// <summary>
/// 将标准 modinfo.json 转换为无 UI 的清单契约。
/// </summary>
public static class ModManifestParser {
    public static ModManifestParseResult Parse(string json) {
        if (string.IsNullOrWhiteSpace(json)) {
            return new(null, [new("ManifestEmpty", string.Empty, "模组清单不能为空。")]);
        }

        try {
            using JsonDocument document = JsonDocument.Parse(json);
            return Parse(document.RootElement);
        }
        catch (JsonException error) {
            return new(null, [new("ManifestJsonInvalid", string.Empty, $"模组清单 JSON 无效：{error.Message}")]);
        }
    }

    public static ModManifestParseResult Parse(JsonElement root) {
        if (root.ValueKind != JsonValueKind.Object) {
            return new(null, [new("ManifestNotObject", string.Empty, "模组清单根节点必须是对象。")]);
        }

        List<ModManifestIssue> issues = [];
        List<ModDependency> dependencies = [];
        if (root.TryGetProperty("Dependencies", out JsonElement dependencyElement)) {
            ParseDependencies(dependencyElement, dependencies, issues);
        }

        ModManifest manifest = new() {
            Name = ReadString(root, "Name"),
            Version = ReadString(root, "Version"),
            ApiVersion = ReadString(root, "ApiVersion"),
            ScVersion = ReadString(root, "ScVersion"),
            Description = ReadString(root, "Description"),
            Author = ReadString(root, "Author"),
            Link = ReadString(root, "Link"),
            PackageName = ReadString(root, "PackageName"),
            GameplayImpactLevel = ReadString(root, "GameplayImpactLevel") ?? "Cosmetic",
            LoadOrder = ReadInt(root, "LoadOrder", 0),
            Preload = ReadBool(root, "Preload"),
            NonPersistent = ReadBool(root, "NonPersistent") || ReadBool(root, "NonPersistentMod"),
            Settings = ReadSettings(root),
            Dependencies = dependencies
        };
        issues.AddRange(ModManifestValidator.Validate(manifest));
        return new(manifest, issues);
    }

    static void ParseDependencies(JsonElement element, List<ModDependency> dependencies, List<ModManifestIssue> issues) {
        if (element.ValueKind == JsonValueKind.Object) {
            foreach (JsonProperty property in element.EnumerateObject()) {
                if (property.Value.ValueKind == JsonValueKind.String) {
                    dependencies.Add(new() {
                        PackageName = property.Name,
                        VersionRange = property.Value.GetString()
                    });
                }
                else if (property.Value.ValueKind == JsonValueKind.Object) {
                    dependencies.Add(new() {
                        PackageName = property.Name,
                        VersionRange = ReadString(property.Value, "Version") ?? "*",
                        Name = ReadString(property.Value, "Name"),
                        Link = ReadString(property.Value, "Link")
                    });
                }
                else {
                    issues.Add(new("DependencyFormatInvalid", $"Dependencies.{property.Name}", "依赖项必须是版本字符串或对象。"));
                }
            }
            return;
        }

        if (element.ValueKind == JsonValueKind.Array) {
            int index = 0;
            foreach (JsonElement item in element.EnumerateArray()) {
                if (item.ValueKind != JsonValueKind.String) {
                    issues.Add(new("DependencyFormatInvalid", $"Dependencies[{index}]", "旧式依赖项必须是字符串。"));
                    index++;
                    continue;
                }

                string value = item.GetString();
                int separator = value.IndexOf(':');
                dependencies.Add(separator < 0
                    ? new() { PackageName = value, VersionRange = "*" }
                    : new() { PackageName = value[..separator], VersionRange = value[(separator + 1)..] });
                index++;
            }
            return;
        }

        issues.Add(new("DependenciesFormatInvalid", "Dependencies", "Dependencies 必须是对象或数组。"));
    }

    static string ReadString(JsonElement objectElement, string propertyName) =>
        objectElement.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    static int ReadInt(JsonElement objectElement, string propertyName, int fallback) =>
        objectElement.TryGetProperty(propertyName, out JsonElement value) && value.TryGetInt32(out int result)
            ? result
            : fallback;

    static bool ReadBool(JsonElement objectElement, string propertyName) =>
        objectElement.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    static JsonElement? ReadSettings(JsonElement objectElement) =>
        objectElement.TryGetProperty("Settings", out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? value.Clone()
            : null;
}

public sealed record ModManifestParseResult(
    ModManifest Manifest,
    IReadOnlyList<ModManifestIssue> Issues) {
    public bool IsValid => Manifest != null && Issues.Count == 0;
}
