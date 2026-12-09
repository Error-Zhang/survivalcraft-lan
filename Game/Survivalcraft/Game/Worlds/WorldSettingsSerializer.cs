using Engine;
using TemplatesDatabase;

namespace Game;

/// <summary>
/// 负责在游戏存档格式和 Simulation 世界配置之间转换。
/// </summary>
public static class WorldSettingsSerializer
{
    public static void Load(WorldSettings target, ValuesDictionary valuesDictionary)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(valuesDictionary);

        target.Identity.Name = valuesDictionary.GetValue<string>("WorldName");
        target.Identity.Seed = valuesDictionary.GetValue("WorldSeedString", string.Empty);
        target.Rules.GameMode = valuesDictionary.GetValue("GameMode", GameMode.Challenging);
        target.EnvironmentRules.EnvironmentBehaviorMode = valuesDictionary.GetValue("EnvironmentBehaviorMode", EnvironmentBehaviorMode.Living);
        target.EnvironmentRules.TimeOfDayMode = valuesDictionary.GetValue("TimeOfDayMode", TimeOfDayMode.Changing);
        target.EnvironmentRules.AreSeasonsChanging = valuesDictionary.GetValue("AreSeasonsChanging", true);
        target.EnvironmentRules.YearDays = valuesDictionary.GetValue("YearDays", 24f);
        target.EnvironmentRules.TimeOfYear = valuesDictionary.GetValue("TimeOfYear", 0.125f);
        target.SessionRules.StartingPositionMode = valuesDictionary.GetValue("StartingPositionMode", StartingPositionMode.Easy);
        target.SessionRules.MaxOnlinePlayerCount = valuesDictionary.GetValue("MaxOnlinePlayerCount", target.SessionRules.MaxOnlinePlayerCount);
        target.EnvironmentRules.AreWeatherEffectsEnabled = valuesDictionary.GetValue("AreWeatherEffectsEnabled", true);
        target.Rules.IsAdventureRespawnAllowed = valuesDictionary.GetValue("IsAdventureRespawnAllowed", true);
        target.Rules.AreAdventureSurvivalMechanicsEnabled = valuesDictionary.GetValue("AreAdventureSurvivalMechanicsEnabled", true);
        target.Rules.AreSupernaturalCreaturesEnabled = valuesDictionary.GetValue("AreSupernaturalCreaturesEnabled", true);
        target.Rules.IsFriendlyFireEnabled = valuesDictionary.GetValue("IsFriendlyFireEnabled", true);
        target.TerrainRules.TerrainGenerationMode = valuesDictionary.GetValue("TerrainGenerationMode", TerrainGenerationMode.Continent);
        target.TerrainRules.IslandSize = valuesDictionary.GetValue("IslandSize", new Vector2(400f, 400f));
        target.TerrainRules.TerrainLevel = valuesDictionary.GetValue("TerrainLevel", 64);
        target.TerrainRules.ShoreRoughness = valuesDictionary.GetValue("ShoreRoughness", 0f);
        target.TerrainRules.TerrainBlockIndex = valuesDictionary.GetValue("TerrainBlockIndex", BuiltInBlocks.Grass);
        target.TerrainRules.TerrainOceanBlockIndex = valuesDictionary.GetValue("TerrainOceanBlockIndex", BuiltInBlocks.Water);
        target.TerrainRules.TemperatureOffset = valuesDictionary.GetValue("TemperatureOffset", 0f);
        target.TerrainRules.HumidityOffset = valuesDictionary.GetValue("HumidityOffset", 0f);
        target.TerrainRules.SeaLevelOffset = valuesDictionary.GetValue("SeaLevelOffset", 0);
        target.TerrainRules.BiomeSize = valuesDictionary.GetValue("BiomeSize", 1f);
        target.SessionRules.Password = valuesDictionary.GetValue("Password", string.Empty);
        target.ContentSettings.BlocksTextureName = valuesDictionary.GetValue("BlockTextureName", string.Empty);
        target.Palette = new WorldPalette(valuesDictionary.GetValue("Palette", new ValuesDictionary()));
        target.SessionRules.RunServer = valuesDictionary.GetValue("RunServer", false);
        target.SessionRules.OpenToLan = valuesDictionary.GetValue("OpenToLan", false);
        target.EnvironmentRules.DaySpeed = valuesDictionary.GetValue("DaySpeed", 1f);
        target.Rules.RecoveryFactor = valuesDictionary.GetValue("RecoveryFactor", 1f);
        target.ContentSettings.DisableBlocks = valuesDictionary.GetValue("DisableBlocks", string.Empty);
        target.ContentSettings.KeywordBlocking = valuesDictionary.GetValue("KeywordBlocking", string.Empty);
        target.Rules.RandomSpawnPosition = valuesDictionary.GetValue("RandomSpawnPosition", false);
        target.Identity.WorldSeed = valuesDictionary.GetValue("WorldSeed", 0);
    }

    public static void Save(WorldSettings source, ValuesDictionary valuesDictionary, bool liveModifiableParametersOnly)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(valuesDictionary);

        valuesDictionary.SetValue("WorldName", source.Identity.Name);
        valuesDictionary.SetValue("GameMode", source.Rules.GameMode);
        valuesDictionary.SetValue("EnvironmentBehaviorMode", source.EnvironmentRules.EnvironmentBehaviorMode);
        valuesDictionary.SetValue("TimeOfDayMode", source.EnvironmentRules.TimeOfDayMode);
        valuesDictionary.SetValue("AreSeasonsChanging", source.EnvironmentRules.AreSeasonsChanging);
        valuesDictionary.SetValue("YearDays", source.EnvironmentRules.YearDays);
        valuesDictionary.SetValue("TimeOfYear", source.EnvironmentRules.TimeOfYear);
        valuesDictionary.SetValue("MaxOnlinePlayerCount", source.SessionRules.MaxOnlinePlayerCount);
        valuesDictionary.SetValue("AreWeatherEffectsEnabled", source.EnvironmentRules.AreWeatherEffectsEnabled);
        valuesDictionary.SetValue("IsAdventureRespawnAllowed", source.Rules.IsAdventureRespawnAllowed);
        valuesDictionary.SetValue("AreAdventureSurvivalMechanicsEnabled", source.Rules.AreAdventureSurvivalMechanicsEnabled);
        valuesDictionary.SetValue("AreSupernaturalCreaturesEnabled", source.Rules.AreSupernaturalCreaturesEnabled);
        valuesDictionary.SetValue("IsFriendlyFireEnabled", source.Rules.IsFriendlyFireEnabled);
        valuesDictionary.SetValue("Password", source.SessionRules.Password);
        valuesDictionary.SetValue("RunServer", source.SessionRules.RunServer);
        valuesDictionary.SetValue("OpenToLan", source.SessionRules.OpenToLan);
        valuesDictionary.SetValue("DaySpeed", source.EnvironmentRules.DaySpeed);
        valuesDictionary.SetValue("RecoveryFactor", source.Rules.RecoveryFactor);
        valuesDictionary.SetValue("DisableBlocks", source.ContentSettings.DisableBlocks);
        valuesDictionary.SetValue("KeywordBlocking", source.ContentSettings.KeywordBlocking);
        valuesDictionary.SetValue("RandomSpawnPosition", source.Rules.RandomSpawnPosition);
        if (!liveModifiableParametersOnly)
        {
            valuesDictionary.SetValue("WorldSeedString", source.Identity.Seed);
            valuesDictionary.SetValue("TerrainGenerationMode", source.TerrainRules.TerrainGenerationMode);
            valuesDictionary.SetValue("IslandSize", source.TerrainRules.IslandSize);
            valuesDictionary.SetValue("TerrainLevel", source.TerrainRules.TerrainLevel);
            valuesDictionary.SetValue("ShoreRoughness", source.TerrainRules.ShoreRoughness);
            valuesDictionary.SetValue("TerrainBlockIndex", source.TerrainRules.TerrainBlockIndex);
            valuesDictionary.SetValue("TerrainOceanBlockIndex", source.TerrainRules.TerrainOceanBlockIndex);
            valuesDictionary.SetValue("TemperatureOffset", source.TerrainRules.TemperatureOffset);
            valuesDictionary.SetValue("HumidityOffset", source.TerrainRules.HumidityOffset);
            valuesDictionary.SetValue("SeaLevelOffset", source.TerrainRules.SeaLevelOffset);
            valuesDictionary.SetValue("BiomeSize", source.TerrainRules.BiomeSize);
            valuesDictionary.SetValue("StartingPositionMode", source.SessionRules.StartingPositionMode);
        }

        valuesDictionary.SetValue("BlockTextureName", source.ContentSettings.BlocksTextureName);
        valuesDictionary.SetValue("Palette", source.Palette.Save());
    }
}
