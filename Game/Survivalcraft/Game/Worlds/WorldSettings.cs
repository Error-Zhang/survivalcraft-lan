using Engine;
using TemplatesDatabase;

namespace Game {
    public class WorldSettings {
        WorldIdentity m_identity;
        WorldGameplayRules m_rules;
        WorldEnvironmentRules m_environmentRules;
        WorldTerrainRules m_terrainRules;
        WorldSessionRules m_sessionRules;
        WorldContentSettings m_contentSettings;

        public WorldIdentity Identity => m_identity ??= new();

        public WorldGameplayRules Rules => m_rules ??= new();

        public WorldEnvironmentRules EnvironmentRules => m_environmentRules ??= new();

        public WorldTerrainRules TerrainRules => m_terrainRules ??= new();

        public WorldSettings() {
            m_identity = new();
            m_rules = new();
            m_environmentRules = new();
            m_terrainRules = new() {
                TerrainBlockIndex = BuiltInBlocks.Grass,
                TerrainOceanBlockIndex = BuiltInBlocks.Water
            };
            m_sessionRules = new();
            m_contentSettings = new();
        }

        public WorldSessionRules SessionRules => m_sessionRules ??= new();

        public WorldContentSettings ContentSettings => m_contentSettings ??= new();

        public WorldPalette Palette = new();

        public void ResetOptionsForNonCreativeMode(WorldSettings originalWorldSettings) {
            if (TerrainRules.TerrainGenerationMode == TerrainGenerationMode.FlatContinent) {
                TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Continent;
            }
            if (TerrainRules.TerrainGenerationMode == TerrainGenerationMode.FlatIsland) {
                TerrainRules.TerrainGenerationMode = TerrainGenerationMode.Island;
            }
            EnvironmentBehaviorMode environmentBehaviorModeBefore = EnvironmentRules.EnvironmentBehaviorMode;
            EnvironmentRules.EnvironmentBehaviorMode = EnvironmentBehaviorMode.Living;
            TimeOfDayMode timeOfDayModeBefore = EnvironmentRules.TimeOfDayMode;
            EnvironmentRules.TimeOfDayMode = TimeOfDayMode.Changing;
            bool areWeatherEffectsEnabledBefore = EnvironmentRules.AreWeatherEffectsEnabled;
            EnvironmentRules.AreWeatherEffectsEnabled = true;
            bool areSurvivalMechanicsEnabledBefore = Rules.AreAdventureSurvivalMechanicsEnabled;
            Rules.AreAdventureSurvivalMechanicsEnabled = true;
            Rules.IsAdventureRespawnAllowed = true;
            TerrainRules.TerrainLevel = 64;
            TerrainRules.ShoreRoughness = 0.5f;
            TerrainRules.TerrainBlockIndex = BuiltInBlocks.Grass;
            if (originalWorldSettings != null) {
                EnvironmentRules.AreSeasonsChanging = originalWorldSettings.EnvironmentRules.AreSeasonsChanging;
                EnvironmentRules.YearDays = originalWorldSettings.EnvironmentRules.YearDays;
                EnvironmentRules.TimeOfYear = originalWorldSettings.EnvironmentRules.TimeOfYear;
            }
            ModsManager.HookAction(
                "ResetOptionsForNonCreativeMode",
                loader => {
                    loader.ResetOptionsForNonCreativeMode(
                        this,
                        environmentBehaviorModeBefore,
                        timeOfDayModeBefore,
                        areWeatherEffectsEnabledBefore,
                        areSurvivalMechanicsEnabledBefore
                    );
                    return false;
                }
            );
        }

        public void Load(ValuesDictionary valuesDictionary) {
            Identity.Name = valuesDictionary.GetValue<string>("WorldName");
            Identity.Seed = valuesDictionary.GetValue("WorldSeedString", string.Empty);
            Rules.GameMode = valuesDictionary.GetValue("GameMode", GameMode.Challenging);
            EnvironmentRules.EnvironmentBehaviorMode = valuesDictionary.GetValue("EnvironmentBehaviorMode", EnvironmentBehaviorMode.Living);
            EnvironmentRules.TimeOfDayMode = valuesDictionary.GetValue("TimeOfDayMode", TimeOfDayMode.Changing);
            EnvironmentRules.AreSeasonsChanging = valuesDictionary.GetValue("AreSeasonsChanging", true);
            EnvironmentRules.YearDays = valuesDictionary.GetValue("YearDays", 24f);
            EnvironmentRules.TimeOfYear = valuesDictionary.GetValue("TimeOfYear", 0.125f);
            SessionRules.StartingPositionMode = valuesDictionary.GetValue("StartingPositionMode", StartingPositionMode.Easy);
            SessionRules.MaxOnlinePlayerCount = valuesDictionary.GetValue("MaxOnlinePlayerCount", SessionRules.MaxOnlinePlayerCount);
            EnvironmentRules.AreWeatherEffectsEnabled = valuesDictionary.GetValue("AreWeatherEffectsEnabled", true);
            Rules.IsAdventureRespawnAllowed = valuesDictionary.GetValue("IsAdventureRespawnAllowed", true);
            Rules.AreAdventureSurvivalMechanicsEnabled = valuesDictionary.GetValue("AreAdventureSurvivalMechanicsEnabled", true);
            Rules.AreSupernaturalCreaturesEnabled = valuesDictionary.GetValue("AreSupernaturalCreaturesEnabled", true);
            Rules.IsFriendlyFireEnabled = valuesDictionary.GetValue("IsFriendlyFireEnabled", true);
            TerrainRules.TerrainGenerationMode = valuesDictionary.GetValue("TerrainGenerationMode", TerrainGenerationMode.Continent);
            TerrainRules.IslandSize = valuesDictionary.GetValue("IslandSize", new Vector2(400f, 400f));
            TerrainRules.TerrainLevel = valuesDictionary.GetValue("TerrainLevel", 64);
            TerrainRules.ShoreRoughness = valuesDictionary.GetValue("ShoreRoughness", 0f);
            TerrainRules.TerrainBlockIndex = valuesDictionary.GetValue("TerrainBlockIndex", BuiltInBlocks.Grass);
            TerrainRules.TerrainOceanBlockIndex = valuesDictionary.GetValue("TerrainOceanBlockIndex", BuiltInBlocks.Water);
            TerrainRules.TemperatureOffset = valuesDictionary.GetValue("TemperatureOffset", 0f);
            TerrainRules.HumidityOffset = valuesDictionary.GetValue("HumidityOffset", 0f);
            TerrainRules.SeaLevelOffset = valuesDictionary.GetValue("SeaLevelOffset", 0);
            TerrainRules.BiomeSize = valuesDictionary.GetValue("BiomeSize", 1f);
            SessionRules.Password = valuesDictionary.GetValue("Password", string.Empty);
            ContentSettings.BlocksTextureName = valuesDictionary.GetValue("BlockTextureName", string.Empty);
            Palette = new WorldPalette(valuesDictionary.GetValue("Palette", new ValuesDictionary()));
            SessionRules.RunServer = valuesDictionary.GetValue("RunServer", false);
            SessionRules.OpenToLan = valuesDictionary.GetValue("OpenToLan", false);
            EnvironmentRules.DaySpeed = valuesDictionary.GetValue("DaySpeed", 1.0f);
            Rules.RecoveryFactor = valuesDictionary.GetValue("RecoveryFactor", 1.0f);
            ContentSettings.DisableBlocks = valuesDictionary.GetValue("DisableBlocks", string.Empty);
            ContentSettings.KeywordBlocking = valuesDictionary.GetValue("KeywordBlocking", string.Empty);
            Rules.RandomSpawnPosition = valuesDictionary.GetValue("RandomSpawnPosition", false);
            Identity.WorldSeed = valuesDictionary.GetValue("WorldSeed", 0);
        }

        public void Save(ValuesDictionary valuesDictionary, bool liveModifiableParametersOnly) {
            valuesDictionary.SetValue("WorldName", Identity.Name);
            valuesDictionary.SetValue("GameMode", Rules.GameMode);
            valuesDictionary.SetValue("EnvironmentBehaviorMode", EnvironmentRules.EnvironmentBehaviorMode);
            valuesDictionary.SetValue("TimeOfDayMode", EnvironmentRules.TimeOfDayMode);
            valuesDictionary.SetValue("AreSeasonsChanging", EnvironmentRules.AreSeasonsChanging);
            valuesDictionary.SetValue("YearDays", EnvironmentRules.YearDays);
            valuesDictionary.SetValue("TimeOfYear", EnvironmentRules.TimeOfYear);
            valuesDictionary.SetValue("MaxOnlinePlayerCount", SessionRules.MaxOnlinePlayerCount);
            valuesDictionary.SetValue("AreWeatherEffectsEnabled", EnvironmentRules.AreWeatherEffectsEnabled);
            valuesDictionary.SetValue("IsAdventureRespawnAllowed", Rules.IsAdventureRespawnAllowed);
            valuesDictionary.SetValue("AreAdventureSurvivalMechanicsEnabled", Rules.AreAdventureSurvivalMechanicsEnabled);
            valuesDictionary.SetValue("AreSupernaturalCreaturesEnabled", Rules.AreSupernaturalCreaturesEnabled);
            valuesDictionary.SetValue("IsFriendlyFireEnabled", Rules.IsFriendlyFireEnabled);
            valuesDictionary.SetValue("Password", SessionRules.Password);
            valuesDictionary.SetValue("RunServer", SessionRules.RunServer);
            valuesDictionary.SetValue("OpenToLan", SessionRules.OpenToLan);
            valuesDictionary.SetValue("DaySpeed", EnvironmentRules.DaySpeed);
            valuesDictionary.SetValue("RecoveryFactor", Rules.RecoveryFactor);
            valuesDictionary.SetValue("DisableBlocks", ContentSettings.DisableBlocks);
            valuesDictionary.SetValue("KeywordBlocking", ContentSettings.KeywordBlocking);
            valuesDictionary.SetValue("RandomSpawnPosition", Rules.RandomSpawnPosition);
            if (!liveModifiableParametersOnly) {
                valuesDictionary.SetValue("WorldSeedString", Identity.Seed);
                valuesDictionary.SetValue("TerrainGenerationMode", TerrainRules.TerrainGenerationMode);
                valuesDictionary.SetValue("IslandSize", TerrainRules.IslandSize);
                valuesDictionary.SetValue("TerrainLevel", TerrainRules.TerrainLevel);
                valuesDictionary.SetValue("ShoreRoughness", TerrainRules.ShoreRoughness);
                valuesDictionary.SetValue("TerrainBlockIndex", TerrainRules.TerrainBlockIndex);
                valuesDictionary.SetValue("TerrainOceanBlockIndex", TerrainRules.TerrainOceanBlockIndex);
                valuesDictionary.SetValue("TemperatureOffset", TerrainRules.TemperatureOffset);
                valuesDictionary.SetValue("HumidityOffset", TerrainRules.HumidityOffset);
                valuesDictionary.SetValue("SeaLevelOffset", TerrainRules.SeaLevelOffset);
                valuesDictionary.SetValue("BiomeSize", TerrainRules.BiomeSize);
                valuesDictionary.SetValue("StartingPositionMode", SessionRules.StartingPositionMode);
            }
            valuesDictionary.SetValue("BlockTextureName", ContentSettings.BlocksTextureName);
            valuesDictionary.SetValue("Palette", Palette.Save());
        }
    }
}
