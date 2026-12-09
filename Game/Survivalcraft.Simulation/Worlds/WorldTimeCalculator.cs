using Engine;

namespace Survivalcraft.Simulation;

/// <summary>
/// 提供不依赖实体、资源和窗口的世界时间计算。
/// </summary>
public static class WorldTimeCalculator
{
    public static double CalculateDay(double totalElapsedGameTime, double timeOfDayOffset, float dayStart, float dayDuration)
    {
        ValidateDayDuration(dayDuration);
        double elapsed = FiniteOrZero(totalElapsedGameTime);
        double offset = FiniteOrZero(timeOfDayOffset);
        double start = FiniteOrZero(dayStart);
        double day = (elapsed + (offset + start) * dayDuration) / dayDuration;
        if (double.IsFinite(day))
        {
            return day;
        }

        return Math.Clamp(elapsed / dayDuration + offset + start, -double.MaxValue, double.MaxValue);
    }

    public static float CalculateTimeOfDay(double totalElapsedGameTime, double timeOfDayOffset, float dayStart, float dayDuration)
    {
        ValidateDayDuration(dayDuration);
        // 先去掉完整天数，避免大日期把日内相位舍入掉。
        double elapsedPhase = FiniteOrZero(totalElapsedGameTime) % dayDuration / dayDuration;
        double phase = elapsedPhase + FiniteOrZero(timeOfDayOffset) % 1d + FiniteOrZero(dayStart) % 1d;
        float normalized = (float)(phase - Math.Floor(phase));
        return normalized == 1f ? float.BitDecrement(1f) : normalized;
    }

    public static bool TryAdvanceToNextPhase(
        double totalElapsedGameTime,
        double timeOfDayOffset,
        float dayStart,
        float dayDuration,
        float dawn,
        float day,
        float dusk,
        float night,
        float phaseTolerance,
        out TimeOfDayMode mode,
        out double updatedOffset)
    {
        ValidateDayDuration(dayDuration);
        float current = CalculateTimeOfDay(totalElapsedGameTime, timeOfDayOffset, dayStart, dayDuration);
        ReadOnlySpan<(TimeOfDayMode Mode, float Center)> phases =
        [
            (TimeOfDayMode.Sunrise, dawn),
            (TimeOfDayMode.Day, day),
            (TimeOfDayMode.Sunset, dusk),
            (TimeOfDayMode.Night, night)
        ];
        float nearestDistance = float.PositiveInfinity;
        mode = default;
        float nextCenter = 0f;
        foreach ((TimeOfDayMode candidate, float center) in phases)
        {
            float distance = UnitCycle.ForwardDistance(current, center);
            // 同一相位中心附近继续向前，避免浮点舍入停在原位。
            if (distance > phaseTolerance && distance < nearestDistance)
            {
                nearestDistance = distance;
                mode = candidate;
                nextCenter = center;
            }
        }

        if (!float.IsFinite(nearestDistance))
        {
            updatedOffset = timeOfDayOffset;
            return false;
        }

        updatedOffset = FiniteOrZero(timeOfDayOffset) + nearestDistance;
        if (UnitCycle.Distance(
                CalculateTimeOfDay(totalElapsedGameTime, updatedOffset, dayStart, dayDuration), nextCenter)
            > phaseTolerance)
        {
            return false;
        }

        return true;
    }

    static double FiniteOrZero(double value) => double.IsFinite(value) ? value : 0d;

    static void ValidateDayDuration(float dayDuration)
    {
        if (!float.IsFinite(dayDuration) || dayDuration <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(dayDuration), "Day duration must be a finite positive value.");
        }
    }
}
