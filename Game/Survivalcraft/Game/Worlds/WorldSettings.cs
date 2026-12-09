using Engine;
using TemplatesDatabase;

namespace Game {
    public class WorldSettings {
        public string Name = string.Empty;


        public string Seed = string.Empty;

        public WorldGameplayRules Rules { get; } = new();

        public WorldEnvironmentRules EnvironmentRules { get; } = new();

        public ushort MaxOnlinePlayerCount = 20;

        public StartingPositionMode StartingPositionMode;

        public bool IsAdventureRespawnAllowed = true;

        public bool AreAdventureSurvivalMechanicsEnabled = true;

        public bool AreSupernaturalCreaturesEnabled = true;

        public bool IsFriendlyFireEnabled = true;

        public TerrainGenerationMode TerrainGenerationMode;

        public Vector2 IslandSize = new(400f, 400f);

        public float BiomeSize = 1f;

        public int TerrainLevel = 64;

        public float ShoreRoughness = 0.5f;

        public int TerrainBlockIndex = BuiltInBlocks.Grass;

        public int TerrainOceanBlockIndex = BuiltInBlocks.Water;

        public float TemperatureOffset;

        public float HumidityOffset;

        public int SeaLevelOffset;

        public string Password = string.Empty;

        public string BlocksTextureName = string.Empty;

        public bool RunServer = false;
        public bool OpenToLan;

        public WorldPalette Palette = new();

        public float RecoveryFactor = 1.0f;

        public string DisableBlocks = string.Empty;

        public string KeywordBlocking = string.Empty;

        public bool RandomSpawnPosition;

        public bool CustomWorldSeed;

        public int WorldSeed;

        public void ResetOptionsForNonCreativeMode(WorldSettings originalWorldSettings) {
            if (TerrainGenerationMode == TerrainGenerationMode.FlatContinent) {
                TerrainGenerationMode = TerrainGenerationMode.Continent;
            }
            if (TerrainGenerationMode == TerrainGenerationMode.FlatIsland) {
                TerrainGenerationMode = TerrainGenerationMode.Island;
            }
            EnvironmentBehaviorMode environmentBehaviorModeBefore = EnvironmentRules.EnvironmentBehaviorMode;
            EnvironmentRules.EnvironmentBehaviorMode = EnvironmentBehaviorMode.Living;
            TimeOfDayMode timeOfDayModeBefore = EnvironmentRules.TimeOfDayMode;
            EnvironmentRules.TimeOfDayMode = TimeOfDayMode.Changing;
            bool areWeatherEffectsEnabledBefore = EnvironmentRules.AreWeatherEffectsEnabled;
            EnvironmentRules.AreWeatherEffectsEnabled = true;
            bool areSurvivalMechanicsEnabledBefore = AreAdventureSurvivalMechanicsEnabled;
            AreAdventureSurvivalMechanicsEnabled = true;
            IsAdventureRespawnAllowed = true;
            TerrainLevel = 64;
            ShoreRoughness = 0.5f;
            TerrainBlockIndex = BuiltInBlocks.Grass;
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
            Name = valuesDictionary.GetValue<string>("WorldName");
            Seed = valuesDictionary.GetValue("WorldSeedString", string.Empty);
            Rules.GameMode = valuesDictionary.GetValue("GameMode", GameMode.Challenging);
            EnvironmentRules.EnvironmentBehaviorMode = valuesDictionary.GetValue("EnvironmentBehaviorMode", EnvironmentBehaviorMode.Living);
            EnvironmentRules.TimeOfDayMode = valuesDictionary.GetValue("TimeOfDayMode", TimeOfDayMode.Changing);
            EnvironmentRules.AreSeasonsChanging = valuesDictionary.GetValue("AreSeasonsChanging", true);
            EnvironmentRules.YearDays = valuesDictionary.GetValue("YearDays", 24f);
            EnvironmentRules.TimeOfYear = valuesDictionary.GetValue("TimeOfYear", 0.125f);
            StartingPositionMode = valuesDictionary.GetValue("StartingPositionMode", StartingPositionMode.Easy);
            MaxOnlinePlayerCount = valuesDictionary.GetValue("MaxOnlinePlayerCount", MaxOnlinePlayerCount);
            EnvironmentRules.AreWeatherEffectsEnabled = valuesDictionary.GetValue("AreWeatherEffectsEnabled", true);
            IsAdventureRespawnAllowed = valuesDictionary.GetValue("IsAdventureRespawnAllowed", true);
            AreAdventureSurvivalMechanicsEnabled = valuesDictionary.GetValue("AreAdventureSurvivalMechanicsEnabled", true);
            AreSupernaturalCreaturesEnabled = valuesDictionary.GetValue("AreSupernaturalCreaturesEnabled", true);
            IsFriendlyFireEnabled = valuesDictionary.GetValue("IsFriendlyFireEnabled", true);
            TerrainGenerationMode = valuesDictionary.GetValue("TerrainGenerationMode", TerrainGenerationMode.Continent);
            IslandSize = valuesDictionary.GetValue("IslandSize", new Vector2(400f, 400f));
            TerrainLevel = valuesDictionary.GetValue("TerrainLevel", 64);
            ShoreRoughness = valuesDictionary.GetValue("ShoreRoughness", 0f);
            TerrainBlockIndex = valuesDictionary.GetValue("TerrainBlockIndex", BuiltInBlocks.Grass);
            TerrainOceanBlockIndex = valuesDictionary.GetValue("TerrainOceanBlockIndex", BuiltInBlocks.Water);
            TemperatureOffset = valuesDictionary.GetValue("TemperatureOffset", 0f);
            HumidityOffset = valuesDictionary.GetValue("HumidityOffset", 0f);
            SeaLevelOffset = valuesDictionary.GetValue("SeaLevelOffset", 0);
            BiomeSize = valuesDictionary.GetValue("BiomeSize", 1f);
            Password = valuesDictionary.GetValue("Password", string.Empty);
            BlocksTextureName = valuesDictionary.GetValue("BlockTextureName", string.Empty);
            Palette = new WorldPalette(valuesDictionary.GetValue("Palette", new ValuesDictionary()));
            RunServer = valuesDictionary.GetValue("RunServer", false);
            OpenToLan = valuesDictionary.GetValue("OpenToLan", false);
            EnvironmentRules.DaySpeed = valuesDictionary.GetValue("DaySpeed", 1.0f);
            RecoveryFactor = valuesDictionary.GetValue("RecoveryFactor", 1.0f);
            DisableBlocks = valuesDictionary.GetValue("DisableBlocks", string.Empty);
            KeywordBlocking = valuesDictionary.GetValue("KeywordBlocking", string.Empty);
            RandomSpawnPosition = valuesDictionary.GetValue("RandomSpawnPosition", false);
            WorldSeed = valuesDictionary.GetValue("WorldSeed", 0);
        }

        public void Save(ValuesDictionary valuesDictionary, bool liveModifiableParametersOnly) {
            valuesDictionary.SetValue("WorldName", Name);
            valuesDictionary.SetValue("GameMode", Rules.GameMode);
            valuesDictionary.SetValue("EnvironmentBehaviorMode", EnvironmentRules.EnvironmentBehaviorMode);
            valuesDictionary.SetValue("TimeOfDayMode", EnvironmentRules.TimeOfDayMode);
            valuesDictionary.SetValue("AreSeasonsChanging", EnvironmentRules.AreSeasonsChanging);
            valuesDictionary.SetValue("YearDays", EnvironmentRules.YearDays);
            valuesDictionary.SetValue("TimeOfYear", EnvironmentRules.TimeOfYear);
            valuesDictionary.SetValue("MaxOnlinePlayerCount", MaxOnlinePlayerCount);
            valuesDictionary.SetValue("AreWeatherEffectsEnabled", EnvironmentRules.AreWeatherEffectsEnabled);
            valuesDictionary.SetValue("IsAdventureRespawnAllowed", IsAdventureRespawnAllowed);
            valuesDictionary.SetValue("AreAdventureSurvivalMechanicsEnabled", AreAdventureSurvivalMechanicsEnabled);
            valuesDictionary.SetValue("AreSupernaturalCreaturesEnabled", AreSupernaturalCreaturesEnabled);
            valuesDictionary.SetValue("IsFriendlyFireEnabled", IsFriendlyFireEnabled);
            valuesDictionary.SetValue("Password", Password);
            valuesDictionary.SetValue("RunServer", RunServer);
            valuesDictionary.SetValue("OpenToLan", OpenToLan);
            valuesDictionary.SetValue("DaySpeed", EnvironmentRules.DaySpeed);
            valuesDictionary.SetValue("RecoveryFactor", RecoveryFactor);
            valuesDictionary.SetValue("DisableBlocks", DisableBlocks);
            valuesDictionary.SetValue("KeywordBlocking", KeywordBlocking);
            valuesDictionary.SetValue("RandomSpawnPosition", RandomSpawnPosition);
            if (!liveModifiableParametersOnly) {
                valuesDictionary.SetValue("WorldSeedString", Seed);
                valuesDictionary.SetValue("TerrainGenerationMode", TerrainGenerationMode);
                valuesDictionary.SetValue("IslandSize", IslandSize);
                valuesDictionary.SetValue("TerrainLevel", TerrainLevel);
                valuesDictionary.SetValue("ShoreRoughness", ShoreRoughness);
                valuesDictionary.SetValue("TerrainBlockIndex", TerrainBlockIndex);
                valuesDictionary.SetValue("TerrainOceanBlockIndex", TerrainOceanBlockIndex);
                valuesDictionary.SetValue("TemperatureOffset", TemperatureOffset);
                valuesDictionary.SetValue("HumidityOffset", HumidityOffset);
                valuesDictionary.SetValue("SeaLevelOffset", SeaLevelOffset);
                valuesDictionary.SetValue("BiomeSize", BiomeSize);
                valuesDictionary.SetValue("StartingPositionMode", StartingPositionMode);
            }
            valuesDictionary.SetValue("BlockTextureName", BlocksTextureName);
            valuesDictionary.SetValue("Palette", Palette.Save());
        }
    }
}
