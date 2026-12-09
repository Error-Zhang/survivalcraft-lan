using Engine;
using Engine.Graphics;
using Engine.Media;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Seasons")]
    public class SubsystemSeasons : Subsystem, IUpdateable {
        public SubsystemGameInfo m_subsystemGameInfo;

        public static Image m_seasonsGradient;

        public static float SummerStart = 0f;

        public static float AutumnStart = 0.25f;

        public static float WinterStart = 0.5f;

        public static float SpringStart = 0.75f;

        public static float MidSummer = UnitCycle.Interpolate(SummerStart, AutumnStart);

        public static float MidAutumn = UnitCycle.Interpolate(AutumnStart, WinterStart);

        public static float MidWinter = UnitCycle.Interpolate(WinterStart, SpringStart);

        public static float MidSpring = UnitCycle.Interpolate(SpringStart, SummerStart);

        public Season Season { get; set; }

        public float TimeOfSeason { get; set; }

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public const string fName = "SubsystemSeasons";

        public static string GetTimeOfYearName(float timeOfYear) {
            TimeOfYearToSeason(timeOfYear, out Season season, out float timeOfSeason);
            int num = timeOfSeason switch {
                < 0.25f => 0,
                >= 0.75f => 2,
                _ => 1
            };
            return LanguageControl.Get(fName, (int)season * 3 + num);
        }

        public static Color GetTimeOfYearColor(float timeOfYear) {
            if (m_seasonsGradient == null) {
                m_seasonsGradient = ContentManager.Get<Image>("Textures/Gui/SeasonsSlider");
            }
            int x = (int)Math.Clamp(MathF.Round(timeOfYear * m_seasonsGradient.Width), 0f, m_seasonsGradient.Width - 1);
            return m_seasonsGradient.GetPixel(x, 0);
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
        }

        public virtual void Update(float dt) {
            TimeOfYearToSeason(m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfYear, out Season season, out float timeOfSeason);
            Season = season;
            TimeOfSeason = timeOfSeason;
        }

        public static void TimeOfYearToSeason(float timeOfYear, out Season season, out float timeOfSeason) {
            if (UnitCycle.Contains(SummerStart, AutumnStart, timeOfYear)) {
                season = Season.Summer;
                timeOfSeason = UnitCycle.ForwardDistance(SummerStart, timeOfYear) / UnitCycle.ForwardDistance(SummerStart, AutumnStart);
            }
            else if (UnitCycle.Contains(AutumnStart, WinterStart, timeOfYear)) {
                season = Season.Autumn;
                timeOfSeason = UnitCycle.ForwardDistance(AutumnStart, timeOfYear) / UnitCycle.ForwardDistance(AutumnStart, WinterStart);
            }
            else if (UnitCycle.Contains(WinterStart, SpringStart, timeOfYear)) {
                season = Season.Winter;
                timeOfSeason = UnitCycle.ForwardDistance(WinterStart, timeOfYear) / UnitCycle.ForwardDistance(WinterStart, SpringStart);
            }
            else {
                season = Season.Spring;
                timeOfSeason = UnitCycle.ForwardDistance(SpringStart, timeOfYear) / UnitCycle.ForwardDistance(SpringStart, SummerStart);
            }
        }
    }
}