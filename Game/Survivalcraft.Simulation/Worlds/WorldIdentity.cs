namespace Survivalcraft.Simulation;

/// <summary>
/// 保存世界的名称和种子身份。
/// </summary>
public sealed class WorldIdentity
{
    /// <summary>
    /// 世界显示名称。
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 用户输入的世界种子文本。
    /// </summary>
    public string Seed { get; set; } = string.Empty;

    /// <summary>
    /// 是否使用自定义整数种子。
    /// </summary>
    public bool CustomWorldSeed { get; set; }

    /// <summary>
    /// 已解析的世界整数种子。
    /// </summary>
    public int WorldSeed { get; set; }
}
