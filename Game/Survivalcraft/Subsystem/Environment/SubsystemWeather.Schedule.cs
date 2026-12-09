using Engine;

namespace Game {
    public partial class SubsystemWeather {
        public virtual void ManualPrecipitationStart() {
            m_precipitationStartTime = m_subsystemGameInfo.TotalElapsedGameTime;
            m_precipitationEndTime = double.PositiveInfinity;
            m_precipitationRampTime = 1f;
            PublishPrecipitationSchedule();
        }

        public virtual void ManualPrecipitationEnd() {
            if (IsPrecipitationStarted) {
                m_precipitationRampTime = 1f;
                m_precipitationEndTime = m_subsystemGameInfo.TotalElapsedGameTime + m_precipitationRampTime;
            }
            PublishPrecipitationSchedule();
        }

        public virtual void ManualFogStart() {
            m_fogStartTime = m_subsystemGameInfo.TotalElapsedGameTime;
            m_fogEndTime = double.PositiveInfinity;
            m_fogRampTime = 3f;
            FogProgress = 0f;
            PublishFogSchedule();
        }

        public virtual void ManualFogEnd() {
            if (IsFogStarted) {
                m_fogRampTime = 3f;
                m_fogEndTime = m_subsystemGameInfo.TotalElapsedGameTime + m_fogRampTime;
            }
            PublishFogSchedule();
        }

        public virtual void UpdatePrecipitation(float dt) {
            if (m_subsystemGameInfo.TotalElapsedGameTime > m_precipitationEndTime) {
                float num = 0f;
                float num2 = 0f;
                float probability = 0f;
                switch (m_subsystemSeasons.Season) {
                    case Season.Summer:
                        num = 1f;
                        num2 = 1f;
                        probability = 0.5f;
                        break;
                    case Season.Autumn:
                        num = 1.5f;
                        num2 = 1f;
                        probability = 0.5f;
                        break;
                    case Season.Winter:
                        num = 1f;
                        num2 = 0f;
                        probability = 0f;
                        break;
                    case Season.Spring:
                        num = 1.5f;
                        num2 = 2f;
                        probability = 1f;
                        break;
                }
                if (m_precipitationEndTime == 0.0) {
                    if (m_subsystemGameInfo.WorldSettings.SessionRules.StartingPositionMode == StartingPositionMode.Hard) {
                        m_precipitationStartTime = m_subsystemGameInfo.TotalElapsedGameTime + 60f * m_random.Float(0f, 2f);
                        m_lightningIntensity = m_random.Float(0.66f, 1f) * num2;
                    }
                    else {
                        m_precipitationStartTime = m_subsystemGameInfo.TotalElapsedGameTime + 60f * m_random.Float(3f, 6f);
                        m_lightningIntensity = m_random.Float(0.33f, 0.66f) * num2;
                    }
                }
                else {
                    m_precipitationStartTime = m_subsystemGameInfo.TotalElapsedGameTime + 60f * m_random.Float(5f, 45f) / num;
                    m_lightningIntensity = m_random.Bool(probability) ? MathUtils.Saturate(m_random.Float(0.33f, 1f) * num2) : 0f;
                }
                m_precipitationEndTime = m_precipitationStartTime + 60f * m_random.Float(3f, 6f);
                m_precipitationRampTime = m_random.Float(10f, 30f);
                PublishPrecipitationSchedule();
            }
            AdvancePrecipitationAndAudio(dt);
        }

        public virtual void UpdatePrecipitationIntensity(float dt) => AdvancePrecipitationAndAudio(dt);

        public virtual void UpdateFogIntensity(float dt) => AdvanceFogIntensity(dt);

        void AdvanceFogIntensity(float dt) {
            FogSeed = MathUtils.Hash((int)MathUtils.Remainder(m_fogStartTime, 1000000.0));
            if (!m_subsystemGameInfo.WorldSettings.EnvironmentRules.AreWeatherEffectsEnabled) {
                FogIntensity = 0f;
                return;
            }

            bool started = IsFogStarted;
            float step = m_fogRampTime > 0f ? dt / m_fogRampTime : dt > 0f ? 1f : 0f;
            FogIntensity = MathUtils.Saturate(FogIntensity + (started ? step : -step));
            double duration = m_fogEndTime - m_fogStartTime;
            if (started && double.IsFinite(duration) && duration > 0.0) {
                FogProgress = MathUtils.Saturate(FogProgress + (float)(dt / duration));
            }
        }

        public virtual void UpdateFog(float dt) {
            if (m_subsystemGameInfo.TotalElapsedGameTime > m_fogEndTime) {
                float num = m_subsystemSeasons.Season == Season.Autumn || m_subsystemSeasons.Season == Season.Winter ? 1.75f : 1f;
                if (m_fogEndTime == 0.0
                    && m_subsystemGameInfo.WorldSettings.SessionRules.StartingPositionMode == StartingPositionMode.Hard) {
                    m_fogStartTime = m_subsystemGameInfo.TotalElapsedGameTime + 60f * m_random.Float(1f, 10f) / num;
                }
                else {
                    m_fogStartTime = m_subsystemGameInfo.TotalElapsedGameTime + 60f * m_random.Float(10f, 40f) / num;
                }
                m_fogEndTime = m_fogStartTime + 60f * m_random.Float(4f, 7f) * num;
                m_fogRampTime = m_random.Float(20f, 40f);
                FogProgress = 0f;
                PublishFogSchedule();
            }
            AdvanceFogIntensity(dt);
        }

        void PublishPrecipitationSchedule() {
            if (!NetworkManager.IsClientRunning) {
                ModsManager.HookAction(nameof(ModLoader.OnNetworkPrecipitationChanged),
                    loader => loader.OnNetworkPrecipitationChanged(m_precipitationStartTime, m_precipitationEndTime, m_lightningIntensity, m_precipitationRampTime));
            }
        }

        void PublishFogSchedule() {
            if (!NetworkManager.IsClientRunning) {
                ModsManager.HookAction(nameof(ModLoader.OnNetworkFogChanged),
                    loader => loader.OnNetworkFogChanged(m_fogStartTime, m_fogRampTime, m_fogEndTime, FogProgress));
            }
        }
    }
}
