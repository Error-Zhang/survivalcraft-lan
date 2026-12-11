namespace Game {
    public class WorldSettings : WorldConfiguration {

        public WorldSettings() {
            TerrainRules.TerrainBlockIndex = BuiltInBlocks.Grass;
            TerrainRules.TerrainOceanBlockIndex = BuiltInBlocks.Water;
        }

        public WorldPalette Palette = new();

        public void ResetOptionsForNonCreativeMode(WorldSettings originalWorldSettings) {
            EnvironmentBehaviorMode environmentBehaviorModeBefore = EnvironmentRules.EnvironmentBehaviorMode;
            TimeOfDayMode timeOfDayModeBefore = EnvironmentRules.TimeOfDayMode;
            bool areWeatherEffectsEnabledBefore = EnvironmentRules.AreWeatherEffectsEnabled;
            bool areSurvivalMechanicsEnabledBefore = Rules.AreAdventureSurvivalMechanicsEnabled;

            WorldRuleNormalizer.ApplyNonCreativeDefaults(
                Rules,
                EnvironmentRules,
                TerrainRules,
                originalWorldSettings?.EnvironmentRules
            );

            TerrainRules.TerrainBlockIndex = BuiltInBlocks.Grass;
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
