namespace Survivalcraft.Simulation;

/// <summary>
/// 保存世界使用的内容资源和内容筛选配置。
/// </summary>
public sealed class WorldContentSettings
{
    /// <summary>
    /// 方块贴图资源名称，由游戏资源层解析。
    /// </summary>
    public string BlocksTextureName { get; set; } = string.Empty;

    /// <summary>
    /// 要禁用的方块配置文本。
    /// </summary>
    public string DisableBlocks { get; set; } = string.Empty;

    /// <summary>
    /// 内容关键字过滤配置文本。
    /// </summary>
    public string KeywordBlocking { get; set; } = string.Empty;
}
