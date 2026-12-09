using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator : IColumnTerrainContentsGenerator {
        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemBottomSuckerBlockBehavior m_subsystemBottomSuckerBlockBehavior;

        public WorldSettings m_worldSettings;

        public int m_seed;

        public Vector2? m_islandSize;

        public Vector2 m_oceanCorner;

        public Vector2 m_temperatureOffset;

        public Vector2 m_humidityOffset;

        public Vector2 m_mountainsOffset;

        public Vector2 m_riversOffset;

        public float TGBiomeScaling;

        public float TGShoreFluctuations;

        public float TGShoreFluctuationsScaling;

        public float TGOceanSlope;

        public float TGOceanSlopeVariation;

        public float TGIslandsFrequency;

        public float TGDensityBias;

        public float TGHeightBias;

        public float TGHillsPercentage;

        public float TGHillsStrength;

        public int TGHillsOctaves;

        public float TGHillsFrequency;

        public float TGHillsPersistence;

        public float TGMountainsStrength;

        public float TGMountainRangeFreq;

        public float TGMountainsPercentage;

        public float TGMountainsDetailFreq;

        public int TGMountainsDetailOctaves;

        public float TGMountainsDetailPersistence;

        public float TGRiversStrength;

        public float TGTurbulenceStrength;

        public float TGTurbulenceFreq;

        public int TGTurbulenceOctaves;

        public float TGTurbulencePersistence;

        public float TGMinTurbulence;

        public float TGTurbulenceZero;

        public float TGSurfaceMultiplier;

        public bool TGWater;

        public bool TGExtras;

        public bool TGCavesAndPockets;

        public virtual int OceanLevel => 64 + m_worldSettings.TerrainRules.SeaLevelOffset;


        readonly BlockRegistrySnapshot m_registry;
        readonly BrushLibrary m_brushes;
        readonly CaveWaterBoundary.SampleFace m_sampleCaveWaterFace;
        BuiltInBlocks.Indices BlockIds => m_registry.BuiltIn;

        public StandardTerrainGenerator(SubsystemTerrain subsystemTerrain) {
            m_subsystemTerrain = subsystemTerrain;
            m_registry = subsystemTerrain.RuntimeServices.BlockRegistry;
            m_brushes = GetBrushLibrary(m_registry);
            m_sampleCaveWaterFace = CopyBaseWaterFace;
            m_subsystemBottomSuckerBlockBehavior = subsystemTerrain.Project.FindSubsystem<SubsystemBottomSuckerBlockBehavior>(true);
            SubsystemGameInfo subsystemGameInfo = subsystemTerrain.Project.FindSubsystem<SubsystemGameInfo>(true);
            m_worldSettings = subsystemGameInfo.WorldSettings;
            m_seed = subsystemGameInfo.WorldSeed;
            m_islandSize = m_worldSettings.TerrainRules.TerrainGenerationMode == TerrainGenerationMode.Island ? new Vector2?(m_worldSettings.TerrainRules.IslandSize) : null;
            Random random = new(m_seed);
            float num = m_islandSize.HasValue ? MathUtils.Min(m_islandSize.Value.X, m_islandSize.Value.Y) : float.MaxValue;
            m_oceanCorner = new Vector2(-200f, -200f);
            m_temperatureOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_humidityOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_mountainsOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_riversOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            TGBiomeScaling = (m_worldSettings.TerrainRules.TerrainGenerationMode == TerrainGenerationMode.Island ? 1f : 1.75f) * m_worldSettings.TerrainRules.BiomeSize;
            TGShoreFluctuations = Math.Clamp(2f * num, 0f, 150f);
            TGShoreFluctuationsScaling = Math.Clamp(0.04f * num, 0.5f, 3f);
            TGOceanSlope = 0.006f;
            TGOceanSlopeVariation = 0.004f;
            TGIslandsFrequency = 0.01f;
            TGDensityBias = 55f;
            TGHeightBias = 1f;
            TGRiversStrength = 1f;
            TGMountainsStrength = 220f;
            TGMountainRangeFreq = 0.0006f;
            TGMountainsPercentage = 0.11f;
            TGMountainsDetailFreq = 0.003f;
            TGMountainsDetailOctaves = 3;
            TGMountainsDetailPersistence = 0.53f;
            TGHillsPercentage = 0.28f;
            TGHillsStrength = 32f;
            TGHillsOctaves = 1;
            TGHillsFrequency = 0.014f;
            TGHillsPersistence = 0.5f;
            TGTurbulenceStrength = 55f;
            TGTurbulenceFreq = 0.03f;
            TGTurbulenceOctaves = 1;
            TGTurbulencePersistence = 0.5f;
            TGMinTurbulence = 0.04f;
            TGTurbulenceZero = 0.84f;
            TGSurfaceMultiplier = 2f;
            TGWater = true;
            TGExtras = true;
            TGCavesAndPockets = true;
            InitializeGenerationPipeline(subsystemTerrain);
        }

        public virtual Vector3 FindCoarseSpawnPosition() {
            Vector2 vector = Vector2.Zero;
            float num = float.MinValue;
            for (int i = 0; i < 1000; i += 5) {
                for (int j = 0; j <= 10; j += 5) {
                    for (int k = 0; k < 2; k++) {
                        float num2;
                        float x;
                        if (k == 0) {
                            num2 = m_oceanCorner.Y + i;
                            x = CalculateOceanShoreX(num2) + j;
                        }
                        else {
                            x = m_oceanCorner.X + i;
                            num2 = CalculateOceanShoreZ(x) + j;
                        }
                        float num3 = ScoreSpawnPosition(Terrain.ToCell(x), Terrain.ToCell(num2));
                        if (num3 > num) {
                            vector = new Vector2(x, num2);
                            num = num3;
                        }
                    }
                }
            }
            Vector3 ans = new(vector.X, CalculateHeight(vector.X, vector.Y), vector.Y);
            ModsManager.HookAction(
                "FindCoarseSpawnPosition",
                loader => {
                    loader.FindCoarseSpawnPosition(this, ref ans);
                    return false;
                }
            );
            return ans;
        }
    }
}
