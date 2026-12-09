using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual float CalculateOceanShoreDistance(float x, float z) {
            if (m_islandSize.HasValue) {
                float num = CalculateOceanShoreX(z);
                float num2 = CalculateOceanShoreZ(x);
                float num3 = CalculateOceanShoreX(z + 1000f) + m_islandSize.Value.X;
                float num4 = CalculateOceanShoreZ(x + 1000f) + m_islandSize.Value.Y;
                return MathUtils.Min(x - num, z - num2, num3 - x, num4 - z);
            }
            float num5 = CalculateOceanShoreX(z);
            float num6 = CalculateOceanShoreZ(x);
            return MathUtils.Min(x - num5, z - num6);
        }

        public virtual float CalculateMountainRangeFactor(float x, float z) => SimplexNoise.OctavedNoise(
            x + m_mountainsOffset.X,
            z + m_mountainsOffset.Y,
            TGMountainRangeFreq / TGBiomeScaling,
            3,
            1.91f,
            0.75f,
            true
        );

        public virtual float CalculateHeight(float x, float z) {
            float num = TGOceanSlope
                + TGOceanSlopeVariation
                * MathUtils.PowSign(2f * SimplexNoise.OctavedNoise(x + m_mountainsOffset.X, z + m_mountainsOffset.Y, 0.01f, 1, 2f, 0.5f) - 1f, 0.5f);
            float num2 = CalculateOceanShoreDistance(x, z);
            float num3 = MathUtils.Saturate(2f - 0.05f * MathF.Abs(num2));
            float num4 = MathUtils.Saturate(MathF.Sin(TGIslandsFrequency * num2));
            float num5 = MathUtils.Saturate(MathUtils.Saturate((0f - num) * num2) - 0.85f * num4);
            float num6 = MathUtils.Saturate(MathUtils.Saturate(0.05f * (0f - num2 - 10f)) - num4);
            float v = CalculateMountainRangeFactor(x, z);
            float f = (1f - num3) * SimplexNoise.OctavedNoise(x, z, 0.001f / TGBiomeScaling, 2, 2f, 0.5f);
            float f2 = (1f - num3) * SimplexNoise.OctavedNoise(x, z, 0.0017f / TGBiomeScaling, 2, 4f, 0.7f);
            float num7 = (1f - num6) * (1f - num3) * Squish(v, 1f - TGHillsPercentage, 1f - TGMountainsPercentage);
            float num8 = (1f - num6) * Squish(v, 1f - TGMountainsPercentage, 1f);
            float num9 = 1f * SimplexNoise.OctavedNoise(x, z, TGHillsFrequency, TGHillsOctaves, 1.93f, TGHillsPersistence);
            float amplitudeStep = MathUtils.Lerp(0.75f * TGMountainsDetailPersistence, 1.33f * TGMountainsDetailPersistence, f);
            float num10 = 1.5f * SimplexNoise.OctavedNoise(x, z, TGMountainsDetailFreq, TGMountainsDetailOctaves, 1.98f, amplitudeStep) - 0.5f;
            float num11 = MathUtils.Lerp(80f, 35f, MathUtils.Saturate(1f * num8 + 0.5f * num7 + MathUtils.Saturate(1f - num2 / 30f)));
            float x2 = MathUtils.Lerp(-2f, -4f, MathUtils.Saturate(num8 + 0.5f * num7));
            float num12 = MathUtils.Saturate(
                1.5f - num11 * MathF.Abs(2f * SimplexNoise.OctavedNoise(x + m_riversOffset.X, z + m_riversOffset.Y, 0.001f, 4, 2f, 0.5f) - 1f)
            );
            float num13 = -50f * num5 + TGHeightBias;
            float num14 = MathUtils.Lerp(0f, 8f, f);
            float num15 = MathUtils.Lerp(0f, -6f, f2);
            float num16 = TGHillsStrength * num7 * num9;
            float num17 = TGMountainsStrength * num8 * num10;
            float f3 = TGRiversStrength * num12;
            float num18 = num13 + num14 + num15 + num17 + num16;
            float num19 = MathUtils.Min(MathUtils.Lerp(num18, x2, f3), num18);
            return Math.Clamp(64f + num19, 10f, 251f);
        }

        public virtual int CalculateTemperature(float x, float z) => Math.Clamp(
            (int)(MathUtils.Saturate(
                    3f * SimplexNoise.OctavedNoise(x + m_temperatureOffset.X, z + m_temperatureOffset.Y, 0.0015f / TGBiomeScaling, 5, 2f, 0.6f)
                    - 1.1f
                    + m_worldSettings.TerrainRules.TemperatureOffset / 16f
                )
                * 16f),
            0,
            15
        );

        public virtual int CalculateHumidity(float x, float z) => Math.Clamp(
            (int)(MathUtils.Saturate(
                    3f * SimplexNoise.OctavedNoise(x + m_humidityOffset.X, z + m_humidityOffset.Y, 0.0012f / TGBiomeScaling, 5, 2f, 0.6f)
                    - 0.9f
                    + m_worldSettings.TerrainRules.HumidityOffset / 16f
                )
                * 16f),
            0,
            15
        );

        public static float Squish(float v, float zero, float one) => MathUtils.Saturate((v - zero) / (one - zero));

        public virtual float CalculateOceanShoreX(float z) => m_oceanCorner.X
            + TGShoreFluctuations * SimplexNoise.OctavedNoise(z, 0f, 0.005f / TGShoreFluctuationsScaling, 4, 1.95f, 1f);

        public virtual float CalculateOceanShoreZ(float x) => m_oceanCorner.Y
            + TGShoreFluctuations * SimplexNoise.OctavedNoise(0f, x, 0.005f / TGShoreFluctuationsScaling, 4, 1.95f, 1f);

        public virtual float CalculateForestDensity(float x, float z) {
            Point2 point = Terrain.ToChunk(new Vector2(x, z));
            bool flag = MathUtils.Hash((uint)(point.X + 1000 * point.Y)) % 1000 < 300;
            return MathUtils.Saturate((SimplexNoise.OctavedNoise(point.X, point.Y, 0.1f, 2, 2f, 0.5f) - 0.25f) / 0.2f + (flag ? 0.6f : 0f));
        }

        public virtual float ScoreSpawnPosition(int x, int z) {
            int num = CalculateTemperature(x, z);
            int num2 = CalculateHumidity(x, z);
            float x2 = CalculateMountainRangeFactor(x, z);
            float num3 = CalculateHeight(x, z);
            float x3 = CalculateHeight(x - 8, z - 8);
            float x4 = CalculateHeight(x - 8, z + 8);
            float x5 = CalculateHeight(x + 8, z - 8);
            float x6 = CalculateHeight(x + 8, z + 8);
            float num4 = MathUtils.Min(num3, MathUtils.Max(x3, x4, x5, x6));
            float x7 = MathUtils.Max(num3, MathUtils.Max(x3, x4, x5, x6)) - num4;
            float num5 = 0f;
            int num6 = 0;
            for (int i = -4; i <= 4; i += 2) {
                for (int j = -4; j <= 4; j += 2) {
                    num5 += CalculateForestDensity(x + i * 16, z + j * 16);
                    num6++;
                }
            }
            num5 /= num6;
            int num7 = Math.Max(Math.Abs(x), Math.Abs(z));
            float num8 = 0f;
            num8 -= 0.001f * DistanceFromRange(num7, 0f, 400f);
            switch (m_worldSettings.SessionRules.StartingPositionMode) {
                case StartingPositionMode.Easy:
                    num8 -= DistanceFromRange(num, 5f, 15f);
                    num8 -= DistanceFromRange(num2, 4f, 15f);
                    num8 -= 2f * DistanceFromRange(num3, 67f, 72f);
                    num8 -= 2f * DistanceFromRange(x7, 0f, 4f);
                    num8 -= 30f * DistanceFromRange(x2, 0f, 0.75f);
                    return num8 - 30f * DistanceFromRange(num5, 0.75f, 1f);
                case StartingPositionMode.Medium:
                    num8 -= DistanceFromRange(num, 3f, 4f);
                    num8 -= 2f * DistanceFromRange(num3, 67f, 76f);
                    num8 -= 2f * DistanceFromRange(x7, 0f, 6f);
                    num8 -= 30f * DistanceFromRange(x2, 0f, 0.8f);
                    return num8 - 30f * DistanceFromRange(num5, 0.5f, 1f);
                default:
                    num8 -= DistanceFromRange(num, 0f, 0f);
                    return num8 - 2f * DistanceFromRange(num3, 67f, 80f);
            }
        }

        public static float DistanceFromRange(float x, float min, float max) {
            if (x < min) {
                return min - x;
            }
            if (x > max) {
                return x - max;
            }
            return 0f;
        }

        public virtual void GenerateSurfaceParameters(TerrainColumn chunk, int x1, int z1, int x2, int z2) {
            for (int i = x1; i < x2; i++) {
                for (int j = z1; j < z2; j++) {
                    int num = i + chunk.Origin.X;
                    int num2 = j + chunk.Origin.Y;
                    int temperature = CalculateTemperature(num, num2);
                    int humidity = CalculateHumidity(num, num2);
                    chunk.SetTemperatureFast(i, j, temperature);
                    chunk.SetHumidityFast(i, j, humidity);
                }
            }
        }
    }
}
