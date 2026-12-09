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


    }
}
