namespace Survivalcraft.Simulation;

/// <summary>
/// 由模拟层持有的世界规则配置。
/// </summary>
/// <remarks>
/// 该类型只包含世界运行所需的规则和内容筛选数据，不依赖窗口、渲染或存档格式。
/// 游戏层可以在此基础上添加调色板等表现资源。
/// </remarks>
public class WorldConfiguration
{
    WorldIdentity m_identity;
    WorldGameplayRules m_rules;
    WorldEnvironmentRules m_environmentRules;
    WorldTerrainRules m_terrainRules;
    WorldSessionRules m_sessionRules;
    WorldContentSettings m_contentSettings;

    /// <summary>世界名称和种子身份。</summary>
    public WorldIdentity Identity => m_identity ??= new();

    /// <summary>玩家行为和游戏模式规则。</summary>
    public WorldGameplayRules Rules => m_rules ??= new();

    /// <summary>昼夜、季节和天气规则。</summary>
    public WorldEnvironmentRules EnvironmentRules => m_environmentRules ??= new();

    /// <summary>地形生成和气候采样规则。</summary>
    public WorldTerrainRules TerrainRules => m_terrainRules ??= new();

    /// <summary>出生点和联机会话规则。</summary>
    public WorldSessionRules SessionRules => m_sessionRules ??= new();

    /// <summary>内容资源和内容筛选设置。</summary>
    public WorldContentSettings ContentSettings => m_contentSettings ??= new();
}
