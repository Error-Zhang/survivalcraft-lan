using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("TimeOfDay")]
    public class SubsystemTimeOfDay : Subsystem {
        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemSeasons m_subsystemSeasons;

        public bool TimeOfDayEnabled = true;

        const float DefaultDayDuration = 1200f;
        float m_dayDuration = DefaultDayDuration;

        public float DayDuration {
            get => m_dayDuration;
            set => m_dayDuration = float.IsFinite(value) && value > 0f ? value : DefaultDayDuration;
        }

        public float DawnStart { get; set; }

        public float DayStart { get; set; }

        public float DuskStart { get; set; }

        public float NightStart { get; set; }

        public float DayInterval => UnitCycle.ForwardDistance(DayStart, DuskStart);

        public float DuskInterval => UnitCycle.ForwardDistance(DuskStart, NightStart);

        public float NightInterval => UnitCycle.ForwardDistance(NightStart, DawnStart);

        public float DawnInterval => UnitCycle.ForwardDistance(DawnStart, DayStart);

        public float Midday => UnitCycle.Interpolate(DayStart, DuskStart);

        public float Middusk => UnitCycle.Interpolate(DuskStart, NightStart);

        public float Midnight => UnitCycle.Interpolate(NightStart, DawnStart);

        public float Middawn => UnitCycle.Interpolate(DawnStart, DayStart);

        public float TimeOfDay => TimeOfDayEnabled ? m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfDayMode switch {
            TimeOfDayMode.Changing => CalculateTimeOfDay(),
            TimeOfDayMode.Night => Midnight,
            TimeOfDayMode.Sunrise => Middawn,
            TimeOfDayMode.Sunset => Middusk,
            _ => Midday
        } : Midday;

        public double Day => CalculateDay(m_subsystemGameInfo.TotalElapsedGameTime);

        public double TimeOfDayOffset { get; set; }

        public double CalculateDay(double totalElapsedGameTime) =>
            WorldTimeCalculator.CalculateDay(totalElapsedGameTime, TimeOfDayOffset, DayStart, DayDuration);

        public float CalculateTimeOfDay(double totalElapsedGameTime) =>
            WorldTimeCalculator.CalculateTimeOfDay(totalElapsedGameTime, TimeOfDayOffset, DayStart, DayDuration);

        public float CalculateTimeOfDay() {
            return CalculateTimeOfDay(m_subsystemGameInfo.TotalElapsedGameTime);
        }

        public TimeOfDayMode? AdvanceToNextPhase() {
            if (!TimeOfDayEnabled || m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfDayMode != TimeOfDayMode.Changing) {
                return null;
            }

            if (WorldTimeCalculator.TryAdvanceToNextPhase(
                    m_subsystemGameInfo.TotalElapsedGameTime,
                    TimeOfDayOffset,
                    DayStart,
                    DayDuration,
                    Middawn,
                    Midday,
                    Middusk,
                    Midnight,
                    phaseTolerance: 1e-6f,
                    out TimeOfDayMode nextMode,
                    out double nextOffset))
            {
                TimeOfDayOffset = nextOffset;
                return nextMode;
            }

            return null;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemSeasons = Project.FindSubsystem<SubsystemSeasons>(true);
            TimeOfDayOffset = valuesDictionary.GetValue<double>("TimeOfDayOffset");
            UpdateStarts();
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("TimeOfDayOffset", TimeOfDayOffset);
        }

        public virtual void UpdateStarts() {
            float num = UnitCycle.Interpolate(WorldSeasonCalculator.SummerStart, WorldSeasonCalculator.AutumnStart);
            float num2 = MathUtils.Remainder(m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfYear - num, 1f);
            float num3 = MathUtils.Lerp(0.2f, 0.4f, 0.5f + 0.5f * MathF.Cos((float)Math.PI * 2f * num2));
            float num4 = 0.4f;
            float num5 = (1f - (num3 + num4)) / 2f;
            DayStart = 0.3f;
            DawnStart = UnitCycle.Add(DayStart, 0f - num5);
            DuskStart = UnitCycle.Add(DayStart, num3);
            NightStart = UnitCycle.Add(DuskStart, num5);
        }
    }
}
