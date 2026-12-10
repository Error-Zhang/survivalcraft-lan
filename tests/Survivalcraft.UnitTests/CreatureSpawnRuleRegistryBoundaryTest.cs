using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CreatureSpawnRuleRegistryBoundaryTest
{
    [Fact]
    public void CreatureRulesUseExplicitRegistrationAndLookup()
    {
        const string name = "Survivalcraft.UnitTests.CreatureSpawnRule";
        Assert.True(SubsystemCreatureSpawn.RegisterCreatureSpawnRule(name, typeof(TestRule)));
        Assert.True(SubsystemCreatureSpawn.TryGetCreatureSpawnRule(name, out Type ruleType));
        Assert.Equal(typeof(TestRule), ruleType);
    }

    sealed class TestRule : SubsystemCreatureSpawn.CreatureType
    {
    }
}
