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

    /// <summary>
    /// 是否允许冒险模式重生。
    /// </summary>
    public bool IsAdventureRespawnAllowed { get; set; } = true;

    /// <summary>
    /// 是否启用冒险模式下的生存机制。
    /// </summary>
    public bool AreAdventureSurvivalMechanicsEnabled { get; set; } = true;

    /// <summary>
    /// 是否允许超自然生物生成。
    /// </summary>
    public bool AreSupernaturalCreaturesEnabled { get; set; } = true;

    /// <summary>
    /// 是否允许玩家之间互相伤害。
    /// </summary>
    public bool IsFriendlyFireEnabled { get; set; } = true;

    /// <summary>
    /// 睡眠时疾病恢复倍率。
    /// </summary>
    public float RecoveryFactor { get; set; } = 1f;

    /// <summary>
    /// 是否在出生时随机选择位置。
    /// </summary>
    public bool RandomSpawnPosition { get; set; }
}
