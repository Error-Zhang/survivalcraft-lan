using System.Text.Json;
using System.IO.Compression;
using Game;
using Survivalcraft.Mods.Contracts;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ModManifestContractTest {
    [Fact]
    public void ParseReadsStandardJsonManifestAndDependencyObjects() {
        ModManifestParseResult result = ModManifestParser.Parse("""
            {
              "Name": "Example Mod",
              "Version": "1.2.3.4",
              "ApiVersion": "[1.9.5.1,)",
              "ScVersion": "2.4.0.0",
              "PackageName": "example.mod",
              "Dependencies": {
                "example.library": { "Version": "^1.0.0", "Name": "Library" }
              }
            }
            """);

        Assert.True(result.IsValid);
        Assert.Equal("Cosmetic", result.Manifest.GameplayImpactLevel);
        Assert.Equal("example.library", result.Manifest.Dependencies[0].PackageName);
        Assert.Equal("Library", result.Manifest.Dependencies[0].Name);
    }

    [Fact]
    public void ValidManifestHasNoContractIssues() {
        ModManifest manifest = new() {
            Name = "Example Mod",
            Version = "1.2.3.4",
            ApiVersion = "[1.9.5.1,)",
            ScVersion = "2.4.0.0",
            PackageName = "example.mod",
            Dependencies = [new ModDependency { PackageName = "example.library", VersionRange = "^1.0.0" }]
        };

        Assert.Empty(ModManifestValidator.Validate(manifest));
    }

    [Fact]
    public void InvalidIdentityAndDuplicateDependenciesAreReported() {
        ModManifest manifest = new() {
            Name = "Example Mod",
            Version = "1.2?",
            ApiVersion = "1.9.5.1",
            ScVersion = "2.4.0.0",
            PackageName = "bad package",
            Dependencies = [
                new ModDependency { PackageName = "example.library", VersionRange = "1.0" },
                new ModDependency { PackageName = "EXAMPLE.LIBRARY", VersionRange = "1.0" }
            ]
        };

        IReadOnlyList<ModManifestIssue> issues = ModManifestValidator.Validate(manifest);
        Assert.Contains(issues, issue => issue.Code == "VersionFormatInvalid" && issue.Path == "Version");
        Assert.Contains(issues, issue => issue.Code == "PackageNameInvalid");
        Assert.Contains(issues, issue => issue.Code == "DuplicateDependency");
    }

    [Fact]
    public void RuntimeLoaderMapsManifestSettingsAndDependencyDetails() {
        ModInfo modInfo = ModsManager.DeserializeJson("""
            {
              "Name": "Example Mod",
              "Version": "1.2.3.4",
              "ApiVersion": "[1.9.5.1,)",
              "ScVersion": "2.4.0.0",
              "PackageName": "example.mod",
              "NonPersistentMod": true,
              "Settings": [],
              "Dependencies": {
                "example.library": { "Name": "Library", "Link": "https://example.invalid/library" }
              }
            }
            """);

        Assert.True(modInfo.NonPersistentMod);
        Assert.Equal(JsonValueKind.Array, modInfo.RawSettings.ValueKind);
        Assert.Contains("example.library", modInfo.Dependencies);
        Assert.True(modInfo.DependencyRanges["example.library"].MinVersion == null);
        Assert.Equal("Library", modInfo.DependencyDetails["example.library"].Name);
        Assert.Equal("https://example.invalid/library", modInfo.DependencyDetails["example.library"].Link);
    }

    [Fact]
    public void RuntimeLoaderRejectsInvalidManifest() {
        Assert.Throws<InvalidDataException>(() => ModsManager.DeserializeJson("""
            {
              "Name": "Broken Mod",
              "Version": "1.2?",
              "ApiVersion": "1.9.5.1",
              "ScVersion": "2.4.0.0",
              "PackageName": "broken.mod"
            }
            """));
    }

    [Fact]
    public void ArchiveReaderTreatsInvalidManifestAsAnUnloadedMod() {
        using MemoryStream archiveData = new();
        using (ZipArchive archive = new(archiveData, ZipArchiveMode.Create, leaveOpen: true)) {
            using StreamWriter writer = new(archive.CreateEntry("modinfo.json").Open());
            writer.Write("{\"Name\":\"Broken Mod\",\"Version\":\"1.2?\",\"ApiVersion\":\"1.9.5.1\",\"ScVersion\":\"2.4.0.0\",\"PackageName\":\"broken.mod\"}");
        }

        archiveData.Position = 0;
        Assert.True(ScmodArchiveReader.TryReadModInfo(archiveData, out ModInfo modInfo));
        Assert.Null(modInfo);
    }
}
