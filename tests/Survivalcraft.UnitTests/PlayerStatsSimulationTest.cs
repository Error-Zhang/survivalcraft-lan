using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class PlayerStatsSimulationTest {
    [Fact]
    public void StatisticsRoundTripPreservesCountersAndDeathRecords() {
        PlayerStats source = new() {
            BlocksDug = 12,
            DistanceTravelled = 4.5,
            HighestLevel = 7.25f
        };
        source.AddDeathRecord(new PlayerStats.DeathRecord(3.5, new(1f, 2f, 3f), "fall"));
        ValuesDictionary values = [];

        source.Save(values);
        PlayerStats restored = new();
        restored.Load(values);

        Assert.Equal(source.BlocksDug, restored.BlocksDug);
        Assert.Equal(source.DistanceTravelled, restored.DistanceTravelled);
        Assert.Equal(source.HighestLevel, restored.HighestLevel);
        PlayerStats.DeathRecord death = Assert.Single(restored.DeathRecords);
        Assert.Equal("fall", death.Cause);
        Assert.Equal(3.5, death.Day);
        Assert.Equal(1f, death.Location.X);
    }

    [Fact]
    public void DeathRecordRejectsMalformedData() {
        PlayerStats.DeathRecord record = new();

        Assert.Throws<InvalidOperationException>(() => record.Load("invalid"));
    }

    [Fact]
    public void PlayerStatsCollectionLoadReplacesExistingEntries() {
        PlayerStatsCollection source = new();
        source.GetOrAdd(3).BlocksPlaced = 8;
        ValuesDictionary values = [];
        source.Save(values);

        PlayerStatsCollection restored = new();
        restored.GetOrAdd(99).BlocksPlaced = 100;
        restored.Load(values);

        Assert.Equal(8, restored.GetOrAdd(3).BlocksPlaced);
        Assert.DoesNotContain(99, restored.Values.Keys);
    }
}
