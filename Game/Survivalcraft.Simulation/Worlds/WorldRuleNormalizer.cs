#nullable enable

namespace Survivalcraft.Simulation;

/// <summary>
/// 提供与客户端资源无关的世界规则归一化操作。
/// </summary>
public static class WorldRuleNormalizer
{
    /// <summary>
    /// 将世界设置调整为非创造模式使用的规则。
    /// </summary>
    /// <param name="gameplay">要修改的游戏规则。</param>
    /// <param name="environment">要修改的环境规则。</param>
    /// <param name="terrain">要修改的地形规则。</param>
    public static void ApplyNonCreativeDefaults(
        WorldGameplayRules gameplay,
        WorldEnvironmentRules environment,
        WorldTerrainRules terrain)
    {
        ApplyNonCreativeDefaults(gameplay, environment, terrain, null);
    }

    /// <summary>
    /// 将世界设置调整为非创造模式使用的规则，并保留指定的季节配置。
    /// </summary>
    /// <param name="gameplay">要修改的游戏规则。</param>
    /// <param name="environment">要修改的环境规则。</param>
    /// <param name="terrain">要修改的地形规则。</param>
    /// <param name="originalEnvironment">可选的原始环境规则。季节设置会从其中保留。</param>
    public static void ApplyNonCreativeDefaults(
        WorldGameplayRules gameplay,
        WorldEnvironmentRules environment,
        WorldTerrainRules terrain,
        WorldEnvironmentRules? originalEnvironment)
    {
        ArgumentNullException.ThrowIfNull(gameplay);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(terrain);

        terrain.TerrainGenerationMode = terrain.TerrainGenerationMode switch {
            TerrainGenerationMode.FlatContinent => TerrainGenerationMode.Continent,
            TerrainGenerationMode.FlatIsland => TerrainGenerationMode.Island,
            _ => terrain.TerrainGenerationMode
        };

        environment.EnvironmentBehaviorMode = EnvironmentBehaviorMode.Living;
        environment.TimeOfDayMode = TimeOfDayMode.Changing;
        environment.AreWeatherEffectsEnabled = true;
        gameplay.AreAdventureSurvivalMechanicsEnabled = true;
        gameplay.IsAdventureRespawnAllowed = true;
        terrain.TerrainLevel = 64;
        terrain.ShoreRoughness = 0.5f;

        if (originalEnvironment is not null)
        {
            environment.AreSeasonsChanging = originalEnvironment.AreSeasonsChanging;
            environment.YearDays = originalEnvironment.YearDays;
            environment.TimeOfYear = originalEnvironment.TimeOfYear;
        }
    }
}
