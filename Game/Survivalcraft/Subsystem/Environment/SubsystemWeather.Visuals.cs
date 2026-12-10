using Engine;

namespace Game;

public partial class SubsystemWeather {
    readonly Random m_precipitationVisualRandom = new();
    int m_precipitationShaftRadius;

    public virtual void Draw(Camera camera, int drawOrder) {
        byte tone = (byte)(255f * MathUtils.Lerp(0.15f, 1f, SubsystemSky.SkyLightIntensity));
        Color rainColor = new(tone, tone, tone);
        Color snowColor = rainColor;
        ModsManager.HookAction(nameof(ModLoader.SetRainAndSnowColor), loader => {
            loader.SetRainAndSnowColor(ref rainColor, ref snowColor);
            return false;
        });
        RainColor = rainColor;
        SnowColor = snowColor;

        Vector2 center = camera.ViewPosition.XZ;
        if (camera.GameWidget is not GameWidget view || !float.IsFinite(center.X) || !float.IsFinite(center.Y)
            || !ShouldCreatePrecipitationShafts(view)) {
            return;
        }

        int visibilityRange = SubsystemTerrain.RuntimeServices.SimulationSettings.VisibilityRange;
        int radius = visibilityRange > 128 ? 9 : visibilityRange <= 64 ? 7 : 8;
        if (radius != m_precipitationShaftRadius) {
            m_precipitationShaftRadius = radius;
            m_lastShaftsUpdatePositions.Clear();
        }
        RefreshPrecipitationShafts(view, center, radius);
    }

    internal bool ShouldCreatePrecipitationShafts(GameWidget view) {
        // 派生天气可直接生成局地降水。原版只在全局正在降水时创建新的粒子竖列。
        if (PrecipitationIntensity > 0f || GetType() != typeof(SubsystemWeather)) {
            return true;
        }
        if (m_activeShafts.TryGetValue(view, out Dictionary<Point2, PrecipitationShaftParticleSystem> shafts)) {
            foreach (PrecipitationShaftParticleSystem shaft in shafts.Values) {
                if (shaft.HasVisibleParticles()) {
                    return false;
                }
            }
            ReleaseWeatherView(view);
        }
        return false;
    }

    void RefreshPrecipitationShafts(GameWidget view, Vector2 center, int radius) {
        if (m_lastShaftsUpdatePositions.TryGetValue(view, out Vector2? previous) && previous is Vector2 last
            && Vector2.DistanceSquared(last, center) <= 1f) {
            return;
        }
        m_lastShaftsUpdatePositions[view] = center;
        Dictionary<Point2, PrecipitationShaftParticleSystem> shafts = GetActiveShafts(view);
        int radiusSquared = radius * radius;
        try {
            foreach (PrecipitationShaftParticleSystem shaft in shafts.Values) {
                if (ShaftDistanceSquared(shaft.Point.X, shaft.Point.Y, center) > radiusSquared + 1) {
                    m_toRemove.Add(shaft);
                }
            }
            foreach (PrecipitationShaftParticleSystem shaft in m_toRemove) {
                m_subsystemParticles.RemoveParticleSystem(shaft);
                shafts.Remove(shaft.Point);
            }
        }
        finally {
            m_toRemove.Clear();
        }

        long minX = (long)Math.Clamp(Math.Floor(center.X) - radius, int.MinValue, int.MaxValue);
        long maxX = (long)Math.Clamp(Math.Floor(center.X) + radius, int.MinValue, int.MaxValue);
        long minZ = (long)Math.Clamp(Math.Floor(center.Y) - radius, int.MinValue, int.MaxValue);
        long maxZ = (long)Math.Clamp(Math.Floor(center.Y) + radius, int.MinValue, int.MaxValue);
        for (long x = minX; x <= maxX; x++) {
            for (long z = minZ; z <= maxZ; z++) {
                Point2 point = new((int)x, (int)z);
                if (ShaftDistanceSquared(x, z, center) <= radiusSquared && !shafts.ContainsKey(point)) {
                    PrecipitationShaftParticleSystem shaft = new(view, this, m_precipitationVisualRandom, point);
                    m_subsystemParticles.AddParticleSystem(shaft);
                    shafts.Add(point, shaft);
                }
            }
        }
    }

    static double ShaftDistanceSquared(long x, long z, Vector2 center) {
        double dx = x + 0.5 - center.X;
        double dz = z + 0.5 - center.Y;
        return dx * dx + dz * dz;
    }

    public virtual Dictionary<Point2, PrecipitationShaftParticleSystem> GetActiveShafts(GameWidget view) {
        if (!m_activeShafts.TryGetValue(view, out Dictionary<Point2, PrecipitationShaftParticleSystem> shafts)) {
            m_activeShafts.Add(view, shafts = []);
        }
        return shafts;
    }
}
