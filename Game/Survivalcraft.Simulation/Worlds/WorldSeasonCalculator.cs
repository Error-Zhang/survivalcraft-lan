using Engine;

namespace Survivalcraft.Simulation;

/// <summary>
/// 提供无资源依赖的季节边界和时间计算。
/// </summary>
public static class WorldSeasonCalculator
{
    public const float SummerStart = 0f;
    public const float AutumnStart = 0.25f;
    public const float WinterStart = 0.5f;
    public const float SpringStart = 0.75f;

    public static float MidSummer => UnitCycle.Interpolate(SummerStart, AutumnStart);
    public static float MidAutumn => UnitCycle.Interpolate(AutumnStart, WinterStart);
    public static float MidWinter => UnitCycle.Interpolate(WinterStart, SpringStart);
    public static float MidSpring => UnitCycle.Interpolate(SpringStart, SummerStart);

    public static void TimeOfYearToSeason(float timeOfYear, out Season season, out float timeOfSeason)
    {
        if (UnitCycle.Contains(SummerStart, AutumnStart, timeOfYear))
        {
            season = Season.Summer;
            timeOfSeason = UnitCycle.ForwardDistance(SummerStart, timeOfYear)
                / UnitCycle.ForwardDistance(SummerStart, AutumnStart);
        }
        else if (UnitCycle.Contains(AutumnStart, WinterStart, timeOfYear))
        {
            season = Season.Autumn;
            timeOfSeason = UnitCycle.ForwardDistance(AutumnStart, timeOfYear)
                / UnitCycle.ForwardDistance(AutumnStart, WinterStart);
        }
        else if (UnitCycle.Contains(WinterStart, SpringStart, timeOfYear))
        {
            season = Season.Winter;
            timeOfSeason = UnitCycle.ForwardDistance(WinterStart, timeOfYear)
                / UnitCycle.ForwardDistance(WinterStart, SpringStart);
        }
        else
        {
            season = Season.Spring;
            timeOfSeason = UnitCycle.ForwardDistance(SpringStart, timeOfYear)
                / UnitCycle.ForwardDistance(SpringStart, SummerStart);
        }
    }
}
