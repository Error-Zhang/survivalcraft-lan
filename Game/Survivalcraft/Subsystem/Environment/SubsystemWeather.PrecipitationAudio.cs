using Engine;

namespace Game;

public partial class SubsystemWeather {
    void AdvancePrecipitationAndAudio(float dt) {
        if (m_subsystemGameInfo.WorldSettings.EnvironmentRules.AreWeatherEffectsEnabled) {
            float step = m_precipitationRampTime > 0f ? dt / m_precipitationRampTime : dt > 0f ? 1f : 0f;
            PrecipitationIntensity = MathUtils.Saturate(PrecipitationIntensity + (IsPrecipitationStarted ? step : -step));
        }
        else {
            PrecipitationIntensity = 0f;
        }

        if (m_rainSound == null) {
            return;
        }
        if (Time.PeriodicEvent(0.33000001311302185, 0.0)) {
            m_targetRainSoundVolume = PrecipitationIntensity > 0f && m_rainVolumeFactor > 0f
                ? MathUtils.Saturate(2f * CalculateStrongestRainExposure() / m_rainVolumeFactor)
                : 0f;
        }
        m_rainSound.Volume = MathUtils.Saturate(MathUtils.Lerp(m_rainSound.Volume,
            SettingsManager.SoundsVolume * m_targetRainSoundVolume, MathUtils.Saturate(5f * dt)));
        if (m_rainSound.Volume > AudioManager.MinAudibleVolume) {
            m_rainSound.Play();
        }
        else {
            m_rainSound.Pause();
        }
    }

    internal float CalculateStrongestRainExposure() {
        float strongest = 0f;
        foreach (Vector3 listener in m_subsystemAudio.ListenerPositions) {
            if (!float.IsFinite(listener.X) || !float.IsFinite(listener.Y) || !float.IsFinite(listener.Z)) {
                continue;
            }

            // 分屏共用一个循环音轨。每个监听位置单独累积雨声，再选择较强的结果。
            long minX = (long)Math.Clamp(Math.Floor(listener.X) - m_rainSoundRadius, int.MinValue, int.MaxValue);
            long maxX = (long)Math.Clamp(Math.Floor(listener.X) + m_rainSoundRadius, int.MinValue, int.MaxValue);
            long minZ = (long)Math.Clamp(Math.Floor(listener.Z) - m_rainSoundRadius, int.MinValue, int.MaxValue);
            long maxZ = (long)Math.Clamp(Math.Floor(listener.Z) + m_rainSoundRadius, int.MinValue, int.MaxValue);
            float exposure = 0f;
            for (long x = minX; x <= maxX; x++) {
                for (long z = minZ; z <= maxZ; z++) {
                    PrecipitationShaftInfo shaft = GetPrecipitationShaftInfo((int)x, (int)z);
                    if (shaft.Type != PrecipitationType.Rain || shaft.Intensity <= 0f) {
                        continue;
                    }
                    float dx = (float)(x + 0.5 - listener.X);
                    float dy = 8f * MathF.Max(shaft.YLimit - listener.Y, 0f);
                    float dz = (float)(z + 0.5 - listener.Z);
                    float distance = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                    exposure += m_subsystemAudio.CalculateVolume(distance, 1f) * shaft.Intensity;
                }
            }
            strongest = MathF.Max(strongest, exposure);
        }
        return strongest;
    }
}
