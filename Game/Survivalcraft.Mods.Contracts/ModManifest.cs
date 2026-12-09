using System.Text.Json;

namespace Survivalcraft.Mods.Contracts;

/// <summary>
/// 模组包的格式无关清单契约。
/// </summary>
public sealed class ModManifest {
    public string PackageName { get; init; }

    public string Name { get; init; }

    public string Version { get; init; }

    public string ApiVersion { get; init; }

    public string ScVersion { get; init; }

    public string Description { get; init; }

    public string Author { get; init; }

    public string Link { get; init; }

    public string GameplayImpactLevel { get; init; } = "Cosmetic";

    public int LoadOrder { get; init; }

    public bool Preload { get; init; }

    public bool NonPersistent { get; init; }

    public JsonElement? Settings { get; init; }

    public IReadOnlyList<ModDependency> Dependencies { get; init; } = [];
}

public sealed class ModDependency {
    public string PackageName { get; init; }

    public string VersionRange { get; init; }

    public string Name { get; init; }

    public string Link { get; init; }
}
