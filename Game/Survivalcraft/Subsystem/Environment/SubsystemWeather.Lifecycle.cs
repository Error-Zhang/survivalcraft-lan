using Engine;
using TemplatesDatabase;

namespace Game {
    public partial class SubsystemWeather {
        const string SavedPrecipitationIntensity = "WeatherIntensity";

        SubsystemGameWidgets m_weatherViews;
        TerrainUpdater m_weatherTerrainUpdater;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            SubsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemBlocksScanner = Project.FindSubsystem<SubsystemBlocksScanner>(true);
            SubsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            SubsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemSeasons = Project.FindSubsystem<SubsystemSeasons>(true);
            LoadWeatherState(valuesDictionary);
            if (!GameRuntimeServices.IsHeadless) {
                m_rainSound = m_subsystemAudio.CreateSound("Audio/Rain");
                m_rainSound.IsLooped = true;
                m_rainSound.Volume = 0f;
                RainSplashParticleSystem = new RainSplashParticleSystem();
                m_subsystemParticles.AddParticleSystem(RainSplashParticleSystem);
                SnowSplashParticleSystem = new SnowSplashParticleSystem();
                m_subsystemParticles.AddParticleSystem(SnowSplashParticleSystem);
                m_rainVolumeFactor = 0f;
                for (int i = -m_rainSoundRadius; i <= m_rainSoundRadius; i++) {
                    for (int j = -m_rainSoundRadius; j <= m_rainSoundRadius; j++) {
                        float distance = MathF.Sqrt(i * i + j * j);
                        m_rainVolumeFactor += m_subsystemAudio.CalculateVolume(distance, 1f);
                    }
                }
            }
            m_weatherViews = Project.FindSubsystem<SubsystemGameWidgets>();
            m_weatherTerrainUpdater = SubsystemTerrain.TerrainUpdater;
            m_subsystemBlocksScanner.ScanningChunkCompleted += OnWeatherColumnScanned;
            m_weatherTerrainUpdater.ChunkInitialized += OnWeatherColumnInitialized;
            if (m_weatherViews != null) {
                m_weatherViews.GameWidgetRemoved += ReleaseWeatherView;
            }
        }

        internal void LoadWeatherState(ValuesDictionary valuesDictionary) {
            m_precipitationStartTime = valuesDictionary.GetValue<double>("WeatherStartTime");
            m_precipitationEndTime = valuesDictionary.GetValue<double>("WeatherEndTime");
            m_precipitationRampTime = valuesDictionary.GetValue("WeatherRampTime", 25f);
            PrecipitationIntensity = valuesDictionary.GetValue(SavedPrecipitationIntensity, 0f);
            m_lightningIntensity = valuesDictionary.GetValue<float>("LightningIntensity");
            m_fogStartTime = valuesDictionary.GetValue<double>("FogStartTime");
            m_fogEndTime = valuesDictionary.GetValue<double>("FogEndTime");
            m_fogRampTime = valuesDictionary.GetValue("FogRampTime", 25f);
            FogIntensity = valuesDictionary.GetValue("FogIntensity", 0f);
            FogProgress = valuesDictionary.GetValue("FogProgress", 0f);
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("WeatherStartTime", m_precipitationStartTime);
            valuesDictionary.SetValue("WeatherEndTime", m_precipitationEndTime);
            valuesDictionary.SetValue("WeatherRampTime", m_precipitationRampTime);
            valuesDictionary.SetValue(SavedPrecipitationIntensity, PrecipitationIntensity);
            valuesDictionary.SetValue("LightningIntensity", m_lightningIntensity);
            valuesDictionary.SetValue("FogStartTime", m_fogStartTime);
            valuesDictionary.SetValue("FogEndTime", m_fogEndTime);
            valuesDictionary.SetValue("FogRampTime", m_fogRampTime);
            valuesDictionary.SetValue("FogIntensity", FogIntensity);
            valuesDictionary.SetValue("FogProgress", FogProgress);
        }

        void OnWeatherColumnScanned(TerrainColumn column) {
            if (m_subsystemGameInfo.WorldSettings.EnvironmentRules.EnvironmentBehaviorMode == EnvironmentBehaviorMode.Living) {
                FreezeThawAndDepositSnow(column, 0.66f, 0.66f, false);
            }
        }

        void OnWeatherColumnInitialized(TerrainColumn column) {
            WorldSettings settings = m_subsystemGameInfo.WorldSettings;
            if (!NetworkManager.IsClientRunning && settings.EnvironmentRules.EnvironmentBehaviorMode == EnvironmentBehaviorMode.Living) {
                FreezeThawAndDepositSnow(column, 1f, 1f, settings.EnvironmentRules.AreWeatherEffectsEnabled);
                FreezeThawAndDepositSnow(column, 0.66f, 0.66f, settings.EnvironmentRules.AreWeatherEffectsEnabled);
            }
        }

        internal void ReleaseWeatherView(GameWidget view) {
            m_lastShaftsUpdatePositions.Remove(view);
            if (m_activeShafts.Remove(view, out Dictionary<Point2, PrecipitationShaftParticleSystem> shafts)) {
                foreach (PrecipitationShaftParticleSystem shaft in shafts.Values) {
                    m_subsystemParticles.RemoveParticleSystem(shaft);
                }
            }
        }

        public override void Dispose() {
            if (m_weatherViews != null) {
                m_weatherViews.GameWidgetRemoved -= ReleaseWeatherView;
                m_weatherViews = null;
            }
            if (m_weatherTerrainUpdater != null) {
                m_weatherTerrainUpdater.ChunkInitialized -= OnWeatherColumnInitialized;
                m_weatherTerrainUpdater = null;
            }
            if (m_subsystemBlocksScanner != null) {
                m_subsystemBlocksScanner.ScanningChunkCompleted -= OnWeatherColumnScanned;
            }

            foreach (GameWidget view in m_activeShafts.Keys.ToArray()) {
                ReleaseWeatherView(view);
            }
            m_lastShaftsUpdatePositions.Clear();
            m_toRemove.Clear();
            if (RainSplashParticleSystem != null) {
                m_subsystemParticles.RemoveParticleSystem(RainSplashParticleSystem);
                RainSplashParticleSystem = null;
            }
            if (SnowSplashParticleSystem != null) {
                m_subsystemParticles.RemoveParticleSystem(SnowSplashParticleSystem);
                SnowSplashParticleSystem = null;
            }
            if (m_rainSound != null) {
                m_subsystemAudio.ReleaseSound(m_rainSound);
                m_rainSound = null;
            }
            base.Dispose();
        }
    }
}
