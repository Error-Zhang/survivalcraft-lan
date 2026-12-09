using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class TimeOfDayPhaseTest {
    [Theory]
    [InlineData(1152921504606846976d, 976d)]
    [InlineData(-1152921504606846976d, -976d)]
    public void LargeElapsedTimesKeepTheExactTimeWithinTheirDay(double elapsed, double remainder) {
        SubsystemTimeOfDay clock = CreateClock();
        clock.TimeOfDayOffset = 0.0625d;
        double position = remainder / 1200d + clock.DayStart + clock.TimeOfDayOffset;
        Assert.Equal((float)(position - Math.Floor(position)), clock.CalculateTimeOfDay(elapsed));
    }

    [Fact]
    public void LargeOffsetsAndMidnightRoundingKeepThePhaseInItsHalfOpenRange() {
        SubsystemTimeOfDay clock = CreateClock();
        clock.DayStart = 0f;
        clock.TimeOfDayOffset = 1152921504606846976d;
        Assert.Equal(0.25f, clock.CalculateTimeOfDay(300));
        Assert.Equal(0.75f, clock.CalculateTimeOfDay(-300));
        Assert.Equal(float.BitDecrement(1f), clock.CalculateTimeOfDay(-1e-8d));
        Assert.Equal(0f, clock.CalculateTimeOfDay(1200));
    }

    [Fact]
    public void InvalidClockValuesFallBackToAFinitePhase() {
        SubsystemTimeOfDay clock = CreateClock();
        clock.TimeOfDayOffset = double.NaN;
        clock.DayDuration = 0f;
        Assert.Equal(1200f, clock.DayDuration);
        Assert.Equal(clock.DayStart, clock.CalculateTimeOfDay(double.PositiveInfinity));
        Assert.Equal(clock.DayStart, clock.CalculateDay(double.NaN));

        clock.TimeOfDayOffset = double.MaxValue;
        Assert.Equal(double.MaxValue, clock.CalculateDay(0));
        Assert.Equal(clock.DayStart, clock.CalculateTimeOfDay(0));
    }

    [Fact]
    public void RepeatedManualChangesAdvanceThroughAllMidpointsWithoutChangingWorldElapsedTime() {
        SubsystemTimeOfDay clock = CreateClock();
        SubsystemGameInfo info = clock.m_subsystemGameInfo;
        info.TotalElapsedGameTime = 725.5;
        clock.TimeOfDayOffset = clock.Midday - (info.TotalElapsedGameTime / clock.DayDuration + clock.DayStart);
        Assert.Equal(clock.Midday, clock.TimeOfDay);
        double initialDay = clock.Day;
        float initialSeason = info.WorldSettings.EnvironmentRules.TimeOfYear;

        Assert.Equal(TimeOfDayMode.Sunset, clock.AdvanceToNextPhase());
        Assert.InRange(UnitCycle.Distance(clock.Middusk, clock.TimeOfDay), 0f, 1e-6f);
        Assert.Equal(TimeOfDayMode.Night, clock.AdvanceToNextPhase());
        Assert.InRange(UnitCycle.Distance(clock.Midnight, clock.TimeOfDay), 0f, 1e-6f);
        Assert.Equal(TimeOfDayMode.Sunrise, clock.AdvanceToNextPhase());
        Assert.InRange(UnitCycle.Distance(clock.Middawn, clock.TimeOfDay), 0f, 1e-6f);
        Assert.Equal(TimeOfDayMode.Day, clock.AdvanceToNextPhase());
        Assert.InRange(UnitCycle.Distance(clock.Midday, clock.TimeOfDay), 0f, 1e-6f);

        Assert.Equal(initialDay + 1d, clock.Day, 6);
        Assert.Equal(725.5, info.TotalElapsedGameTime);
        Assert.Equal(initialSeason, info.WorldSettings.EnvironmentRules.TimeOfYear);
    }

    [Fact]
    public void ManualChangeDoesNotAccumulateOffsetInFixedTimeModes() {
        SubsystemTimeOfDay clock = CreateClock();
        clock.TimeOfDayOffset = 0.125d;
        clock.m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfDayMode = TimeOfDayMode.Night;

        Assert.Null(clock.AdvanceToNextPhase());
        Assert.Equal(0.125d, clock.TimeOfDayOffset);
        Assert.Equal(clock.Midnight, clock.TimeOfDay);
    }

    static SubsystemTimeOfDay CreateClock() {
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.EnvironmentRules.TimeOfYear = 0.53f;
        SubsystemTimeOfDay clock = new() { m_subsystemGameInfo = new SubsystemGameInfo { WorldSettings = settings } };
        clock.UpdateStarts();
        return clock;
    }
}
