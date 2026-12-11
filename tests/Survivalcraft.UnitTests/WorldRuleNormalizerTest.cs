using Survivalcraft.Simulation;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WorldRuleNormalizerTest {
    [Fact]
    public void NonCreativeDefaultsPreserveSeasonSettings() {
        WorldGameplayRules gameplay = new();
        WorldEnvironmentRules environment = new() {
            EnvironmentBehaviorMode = EnvironmentBehaviorMode.Static,
            TimeOfDayMode = TimeOfDayMode.Night,
            AreWeatherEffectsEnabled = false,
            AreSeasonsChanging = false,
            YearDays = 48f,
            TimeOfYear = 0.75f
        };
        WorldEnvironmentRules original = new() {
            AreSeasonsChanging = true,
            YearDays = 12f,
            TimeOfYear = 0.25f
        };
        WorldTerrainRules terrain = new() {
            TerrainGenerationMode = TerrainGenerationMode.FlatIsland,
            TerrainLevel = 120,
            ShoreRoughness = 0.2f
        };

        WorldRuleNormalizer.ApplyNonCreativeDefaults(gameplay, environment, terrain, original);

        Assert.Equal(TerrainGenerationMode.Island, terrain.TerrainGenerationMode);
        Assert.Equal(64, terrain.TerrainLevel);
        Assert.Equal(0.5f, terrain.ShoreRoughness);
        Assert.Equal(EnvironmentBehaviorMode.Living, environment.EnvironmentBehaviorMode);
        Assert.Equal(TimeOfDayMode.Changing, environment.TimeOfDayMode);
        Assert.True(environment.AreWeatherEffectsEnabled);
        Assert.True(gameplay.AreAdventureSurvivalMechanicsEnabled);
        Assert.True(gameplay.IsAdventureRespawnAllowed);
        Assert.True(environment.AreSeasonsChanging);
        Assert.Equal(12f, environment.YearDays);
        Assert.Equal(0.25f, environment.TimeOfYear);
    }
}
