using Engine;
using Engine.Audio;

using GameEntitySystem;

namespace Game {
    [SubsystemTemplate("Weather")]
    public partial class SubsystemWeather : Subsystem, IDrawable, IUpdateable {

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemBlocksScanner m_subsystemBlocksScanner;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemAudio m_subsystemAudio;

        public SubsystemSeasons m_subsystemSeasons;

        public Random m_random = new();

        internal readonly Dictionary<GameWidget, Dictionary<Point2, PrecipitationShaftParticleSystem>> m_activeShafts = [];

        internal readonly List<PrecipitationShaftParticleSystem> m_toRemove = [];

        internal readonly Dictionary<GameWidget, Vector2?> m_lastShaftsUpdatePositions = [];

        public float m_targetRainSoundVolume;

        public double m_precipitationStartTime;

        public double m_precipitationEndTime;

        public float m_precipitationRampTime;

        public float m_lightningIntensity;

        public double m_fogStartTime;

        public double m_fogEndTime;

        public float m_fogRampTime;

        public const int m_rainSoundRadius = 7;

        public float m_rainVolumeFactor;

        public Sound m_rainSound;

        public int[] m_shuffledOrder;

        public static int[] m_drawOrders = [50];

        public SubsystemTerrain SubsystemTerrain { get; set; }

        public SubsystemSky SubsystemSky { get; set; }

        public SubsystemTime SubsystemTime { get; set; }

        public virtual RainSplashParticleSystem RainSplashParticleSystem { get; set; }

        public virtual SnowSplashParticleSystem SnowSplashParticleSystem { get; set; }

        public virtual Color RainColor { get; set; }

        public virtual Color SnowColor { get; set; }

        public virtual float PrecipitationIntensity { get; set; }

        public virtual int FogSeed { get; set; }

        public virtual float FogProgress { get; set; }

        public virtual float FogIntensity { get; set; }

        public virtual bool IsPrecipitationStarted {
            get {
                if (m_subsystemGameInfo.TotalElapsedGameTime >= m_precipitationStartTime) {
                    return m_subsystemGameInfo.TotalElapsedGameTime < m_precipitationEndTime - m_precipitationRampTime;
                }
                return false;
            }
        }

        public virtual bool IsFogStarted {
            get {
                if (m_subsystemGameInfo.TotalElapsedGameTime >= m_fogStartTime) {
                    return m_subsystemGameInfo.TotalElapsedGameTime < m_fogEndTime - m_fogRampTime;
                }
                return false;
            }
        }

        public int[] DrawOrders => m_drawOrders;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public static Func<int, int> GetTemperatureAdjustmentAtHeight =
            y => (int)MathF.Round(y > 64 ? -0.0008f * MathUtils.Sqr(y - 64) : 0.1f * (64 - y));

        public static Func<int, int, bool> IsPlaceFrozen = (temperature, y) => temperature + GetTemperatureAdjustmentAtHeight(y) <= 0;
        public static Func<int, int, bool> ShaftHasSnowOnIce = (x, z) => MathUtils.Hash((uint)((x & 0xFFFF) | (z << 16))) > 429496729;

        public virtual PrecipitationShaftInfo GetPrecipitationShaftInfo(int x, int z) {
            int shaftValue = SubsystemTerrain.Terrain.GetShaftValue(x, z);
            int seasonalTemperature = SubsystemTerrain.Terrain.GetSeasonalTemperature(shaftValue);
            int num = Terrain.ExtractTopHeight(shaftValue);
            PrecipitationShaftInfo result;
            if (IsPlaceFrozen(seasonalTemperature, num)) {
                result = default;
                result.Intensity = PrecipitationIntensity;
                result.Type = PrecipitationType.Snow;
                result.YLimit = num + 1;
                return result;
            }
            int seasonalHumidity = SubsystemTerrain.Terrain.GetSeasonalHumidity(shaftValue);
            if (seasonalTemperature <= 8
                || seasonalHumidity >= 8) {
                result = default;
                result.Intensity = PrecipitationIntensity;
                result.Type = PrecipitationType.Rain;
                result.YLimit = num + 1;
                return result;
            }
            result = default;
            result.Intensity = 0f;
            result.Type = PrecipitationType.Rain;
            result.YLimit = num + 1;
            return result;
        }

        public virtual void ManualLightingStrike(Vector3 position, Vector3 direction) {
            int num = Terrain.ToCell(position.X + direction.X * 32f);
            int num2 = Terrain.ToCell(position.Z + direction.Z * 32f);
            Vector3? vector = null;
            for (int i = 0; i < 300; i++) {
                int num3 = m_random.Int(-8, 8);
                int num4 = m_random.Int(-8, 8);
                int num5 = num + num3;
                int num6 = num2 + num4;
                int num7 = SubsystemTerrain.Terrain.CalculateTopmostCellHeight(num5, num6);
                if (!vector.HasValue
                    || num7 > vector.Value.Y) {
                    vector = new Vector3(num5, num7, num6);
                }
            }
            if (vector.HasValue) {
                SubsystemSky.MakeLightningStrike(vector.Value, true);
            }
        }

        public virtual void Update(float dt) {
            if (!NetworkManager.IsClientRunning) {
                UpdatePrecipitation(dt);
                UpdateLightning(dt);
                UpdateFog(dt);
            }
            else {
                // 客户端不生成天气，但需要根据服务端同步的时间参数更新强度
                UpdatePrecipitationIntensity(dt);
                UpdateFogIntensity(dt);
            }
        }
    }
}
