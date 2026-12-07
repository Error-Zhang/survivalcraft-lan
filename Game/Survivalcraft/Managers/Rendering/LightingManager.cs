using Engine;

namespace Game {
    public static class LightingManager {
        public static readonly float LightAmbient = 0.5f;

        public static readonly Vector3 DirectionToLight1 = new(0.12f, 0.25f, 0.34f);

        public static readonly Vector3 DirectionToLight2 = new(-0.12f, 0.25f, -0.34f);

        public static readonly float[] LightIntensityByLightValue = new float[16];

        public static readonly float[] LightIntensityByLightValueAndFace = new float[96];

        public static bool Loaded;

        public static void Initialize() {
            if (Loaded) {
                return;
            }
            SettingsManager.SettingChanged += delegate (string name) {
                if (name == "Brightness") {
                    CalculateLightingTables();
                }
            };
            CalculateLightingTables();
            Loaded = true;
        }

        public static float CalculateLighting(Vector3 normal) => LightAmbient
            + MathUtils.Max(Vector3.Dot(normal, DirectionToLight1), 0f)
            + MathUtils.Max(Vector3.Dot(normal, DirectionToLight2), 0f);

        public static float? CalculateSmoothLight(SubsystemTerrain subsystemTerrain, Vector3 p) {
            p -= new Vector3(0.5f);
            const float horizontalLimit = (long)int.MaxValue + 1;
            if (!(p.X is >= int.MinValue and < horizontalLimit)
                || !(p.Y is >= 0f and <= TerrainColumn.HeightMinusOne)
                || !(p.Z is >= int.MinValue and < horizontalLimit)) {
                return null;
            }

            int x0 = (int)MathF.Floor(p.X);
            int y0 = (int)MathF.Floor(p.Y);
            int z0 = (int)MathF.Floor(p.Z);
            int x1 = (int)MathF.Ceiling(p.X);
            int y1 = (int)MathF.Ceiling(p.Y);
            int z1 = (int)MathF.Ceiling(p.Z);
            Span<(int Lower, int Upper)> samples = stackalloc (int, int)[4];
            if (!TerrainLightSampler.TryReadGrid(subsystemTerrain.Terrain, new Point3(x0, y0, z0), new Point3(x1, y1, z1), samples)) {
                return null;
            }

            float fx = p.X - x0;
            float fy = p.Y - y0;
            float fz = p.Z - z0;
            float lowerZ0 = MathUtils.Lerp(samples[0].Lower, samples[1].Lower, fx);
            float lowerZ1 = MathUtils.Lerp(samples[2].Lower, samples[3].Lower, fx);
            float upperZ0 = MathUtils.Lerp(samples[0].Upper, samples[1].Upper, fx);
            float upperZ1 = MathUtils.Lerp(samples[2].Upper, samples[3].Upper, fx);
            float light = MathUtils.Lerp(MathUtils.Lerp(lowerZ0, upperZ0, fy), MathUtils.Lerp(lowerZ1, upperZ1, fy), fz);
            int lowerIndex = (int)MathF.Floor(light);
            int upperIndex = (int)MathF.Ceiling(light);
            float fraction = light - lowerIndex;
            ModsManager.HookAction("CalculateSmoothLight", loader => {
                loader.CalculateSmoothLight(subsystemTerrain, p, ref fraction);
                return false;
            });
            return MathUtils.Lerp(LightIntensityByLightValue[lowerIndex], LightIntensityByLightValue[upperIndex], fraction);
        }

        public static void CalculateLightingTables() {
            float brightness = SettingsManager.Brightness;
            ModsManager.HookAction(
                "CalculateLighting",
                modLoader => {
                    modLoader.CalculateLighting(ref brightness);
                    return false;
                }
            );
            float x = MathUtils.Lerp(0f, 0.1f, brightness);
            for (int i = 0; i < 16; i++) {
                LightIntensityByLightValue[i] = MathUtils.Saturate(MathUtils.Lerp(x, 1f, MathF.Pow(i / 15f, 1.25f)));
            }
            for (int j = 0; j < 6; j++) {
                float num = CalculateLighting(CellFace.FaceToVector3(j));
                for (int k = 0; k < 16; k++) {
                    LightIntensityByLightValueAndFace[k + j * 16] = LightIntensityByLightValue[k] * num;
                }
            }
        }
    }
}