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

        public Season Season { get; set; }

        public float TimeOfSeason { get; set; }

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public const string fName = "SubsystemSeasons";

        public static string GetTimeOfYearName(float timeOfYear) {
            WorldSeasonCalculator.TimeOfYearToSeason(timeOfYear, out Season season, out float timeOfSeason);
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
            WorldSeasonCalculator.TimeOfYearToSeason(m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfYear, out Season season, out float timeOfSeason);
            Season = season;
            TimeOfSeason = timeOfSeason;
        }

    }
}
