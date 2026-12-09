namespace Survivalcraft.Simulation;

/// <summary>
/// 描述世界对玩家行为生效的基础游戏规则。
/// </summary>
public sealed class WorldGameplayRules
{
    /// <summary>
    /// 当前世界使用的游戏模式。
    /// </summary>
    public GameMode GameMode { get; set; } = GameMode.Survival;
}
