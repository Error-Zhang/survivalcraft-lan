namespace Survivalcraft.Simulation;

/// <summary>
/// 保存世界会话和出生点配置。
/// </summary>
public sealed class WorldSessionRules
{
    /// <summary>
    /// 世界允许同时在线的玩家数量。
    /// </summary>
    public ushort MaxOnlinePlayerCount { get; set; } = 20;

    /// <summary>
    /// 进入世界所需的密码。
    /// </summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// 是否启动服务端模式。
    /// </summary>
    public bool RunServer { get; set; }

    /// <summary>
    /// 是否开放局域网发现。
    /// </summary>
    public bool OpenToLan { get; set; }

    /// <summary>
    /// 玩家出生点选择规则。
    /// </summary>
    public StartingPositionMode StartingPositionMode { get; set; } = StartingPositionMode.Easy;
}
