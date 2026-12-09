namespace Survivalcraft.Simulation;

/// <summary>
/// 描述世界环境、季节和昼夜系统使用的规则。
/// </summary>
public sealed class WorldEnvironmentRules
{
    /// <summary>
    /// 环境行为模式。
    /// </summary>
    public EnvironmentBehaviorMode EnvironmentBehaviorMode { get; set; } = EnvironmentBehaviorMode.Living;

    /// <summary>
    /// 昼夜时间模式。
    /// </summary>
    public TimeOfDayMode TimeOfDayMode { get; set; } = TimeOfDayMode.Changing;

    /// <summary>
    /// 是否推进季节。
    /// </summary>
    public bool AreSeasonsChanging { get; set; } = true;

    /// <summary>
    /// 世界一年包含的游戏天数。
    /// </summary>
    public float YearDays { get; set; } = 24f;

    /// <summary>
    /// 当前世界时间，范围为 [0, 1)。
    /// </summary>
    public float TimeOfYear { get; set; } = 0.125f;

    /// <summary>
    /// 是否生成和调度天气效果。
    /// </summary>
    public bool AreWeatherEffectsEnabled { get; set; } = true;

    /// <summary>
    /// 世界时间相对于默认速度的倍率。
    /// </summary>
    public float DaySpeed { get; set; } = 1f;
}