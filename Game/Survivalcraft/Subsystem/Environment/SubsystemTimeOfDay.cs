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

        public double CalculateDay(double totalElapsedGameTime) {
            double elapsed = FiniteOrZero(totalElapsedGameTime);
            double offset = FiniteOrZero(TimeOfDayOffset);
            double start = FiniteOrZero(DayStart);
            double day = (elapsed + (offset + start) * DayDuration) / DayDuration;
            if (double.IsFinite(day)) {
                return day;
            }
            return Math.Clamp(elapsed / DayDuration + offset + start, -double.MaxValue, double.MaxValue);
        }

        public float CalculateTimeOfDay(double totalElapsedGameTime) => CalculatePhase(totalElapsedGameTime, TimeOfDayOffset);

        float CalculatePhase(double totalElapsedGameTime, double offset) {
            // 在合并相位前分别去掉完整天数，避免大日期把日内时间舍入掉。
            double elapsedPhase = FiniteOrZero(totalElapsedGameTime) % DayDuration / DayDuration;
            double phase = elapsedPhase + FiniteOrZero(offset) % 1d + FiniteOrZero(DayStart) % 1d;
            float normalized = (float)(phase - Math.Floor(phase));
            return normalized == 1f ? float.BitDecrement(1f) : normalized;
        }

        static double FiniteOrZero(double value) => double.IsFinite(value) ? value : 0d;

        public float CalculateTimeOfDay() {
            return CalculateTimeOfDay(m_subsystemGameInfo.TotalElapsedGameTime);
        }

        public TimeOfDayMode? AdvanceToNextPhase() {
            if (!TimeOfDayEnabled || m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfDayMode != TimeOfDayMode.Changing) {
                return null;
            }

            const float phaseTolerance = 1e-6f;
            double elapsed = m_subsystemGameInfo.TotalElapsedGameTime;
            float current = CalculateTimeOfDay(elapsed);
            ReadOnlySpan<(TimeOfDayMode Mode, float Center)> phases = [
                (TimeOfDayMode.Sunrise, Middawn), (TimeOfDayMode.Day, Midday),
                (TimeOfDayMode.Sunset, Middusk), (TimeOfDayMode.Night, Midnight)
            ];
            float nearestDistance = float.PositiveInfinity;
            TimeOfDayMode? nextMode = null;
            float nextCenter = 0f;
            foreach ((TimeOfDayMode mode, float center) in phases) {
                float distance = UnitCycle.ForwardDistance(current, center);
                // 同一相位中心附近仍继续向前，避免浮点舍入使连续切换停在原位。
                if (distance > phaseTolerance && distance < nearestDistance) {
                    nearestDistance = distance;
                    nextMode = mode;
                    nextCenter = center;
                }
            }

            if (nextMode == null) {
                return null;
            }
            double nextOffset = FiniteOrZero(TimeOfDayOffset) + nearestDistance;
            if (UnitCycle.Distance(CalculatePhase(elapsed, nextOffset), nextCenter) > phaseTolerance) {
                return null;
            }
            TimeOfDayOffset = nextOffset;
            return nextMode;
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
            float num = UnitCycle.Interpolate(SubsystemSeasons.SummerStart, SubsystemSeasons.AutumnStart);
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
