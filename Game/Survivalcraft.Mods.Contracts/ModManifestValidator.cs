using System;
using System.Linq;

namespace Survivalcraft.Mods.Contracts;

/// <summary>
/// 校验标准模组清单的结构约束。
/// </summary>
public static class ModManifestValidator {
    public static IReadOnlyList<ModManifestIssue> Validate(ModManifest manifest) {
        List<ModManifestIssue> issues = [];
        if (manifest == null) {
            issues.Add(new("ManifestMissing", string.Empty, "模组清单不能为空。"));
            return issues;
        }

        Require(manifest.Name, "Name", issues);
        RequireVersionToken(manifest.Version, "Version", issues);
        RequireVersionToken(manifest.ApiVersion, "ApiVersion", issues);
        Require(manifest.ScVersion, "ScVersion", issues);
        RequirePackageName(manifest.PackageName, "PackageName", issues);
        ValidateDependencies(manifest.Dependencies, issues);
        return issues;
    }

    static void ValidateDependencies(IReadOnlyList<ModDependency> dependencies, List<ModManifestIssue> issues) {
        if (dependencies == null) {
            return;
        }

        HashSet<string> packageNames = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < dependencies.Count; index++) {
            ModDependency dependency = dependencies[index];
            string path = $"Dependencies[{index}]";
            if (dependency == null) {
                issues.Add(new("DependencyMissing", path, "依赖项不能为空。"));
                continue;
            }

            RequirePackageName(dependency.PackageName, $"{path}.PackageName", issues);
            if (!string.IsNullOrWhiteSpace(dependency.PackageName)
                && !packageNames.Add(dependency.PackageName)) {
                issues.Add(new("DuplicateDependency", $"{path}.PackageName", "依赖包名不能重复。"));
            }

            if (string.IsNullOrWhiteSpace(dependency.VersionRange)) {
                issues.Add(new("DependencyVersionMissing", $"{path}.VersionRange", "依赖版本范围不能为空。"));
            }
        }
    }

    static void Require(string value, string path, List<ModManifestIssue> issues) {
        if (string.IsNullOrWhiteSpace(value)) {
            issues.Add(new("RequiredFieldMissing", path, $"字段 {path} 不能为空。"));
        }
    }

    static void RequireVersionToken(string value, string path, List<ModManifestIssue> issues) {
        Require(value, path, issues);
        if (string.IsNullOrWhiteSpace(value)) {
            return;
        }

        foreach (char character in value) {
            if (!(char.IsAsciiDigit(character) || character is '.' or '-' or '+' or '[' or ']' or '(' or ')' or ',' or '<' or '>' or '=' or '^' or '~' or '*' or ' ')) {
                issues.Add(new("VersionFormatInvalid", path, $"字段 {path} 包含无效字符。"));
                return;
            }
        }
    }

    static void RequirePackageName(string value, string path, List<ModManifestIssue> issues) {
        Require(value, path, issues);
        if (string.IsNullOrWhiteSpace(value)) {
            return;
        }

        if (value.Length > 128
            || !char.IsAsciiLetterOrDigit(value[0])
            || value.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'))) {
            issues.Add(new("PackageNameInvalid", path, "包名必须以字母或数字开头，只能包含字母、数字、点、短横线和下划线。"));
        }
    }
}

public sealed record ModManifestIssue(string Code, string Path, string Message);
