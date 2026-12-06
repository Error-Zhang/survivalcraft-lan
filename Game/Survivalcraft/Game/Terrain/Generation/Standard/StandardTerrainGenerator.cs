using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator : IColumnTerrainContentsGenerator {
        public class CavePoint {
            public Vector3 Position;

            public Vector3 Direction;

            public int BrushType;

            public int Length;

            public int StepsTaken;
        }

        public static List<TerrainBrush> m_coalBrushes;

        public static List<TerrainBrush> m_ironBrushes;

        public static List<TerrainBrush> m_copperBrushes;

        public static List<TerrainBrush> m_saltpeterBrushes;

        public static List<TerrainBrush> m_sulphurBrushes;

        public static List<TerrainBrush> m_diamondBrushes;

        public static List<TerrainBrush> m_germaniumBrushes;

        public static List<TerrainBrush> m_dirtPocketBrushes;

        public static List<TerrainBrush> m_gravelPocketBrushes;

        public static List<TerrainBrush> m_limestonePocketBrushes;

        public static List<TerrainBrush> m_sandPocketBrushes;

        public static List<TerrainBrush> m_basaltPocketBrushes;

        public static List<TerrainBrush> m_granitePocketBrushes;

        public static List<TerrainBrush> m_clayPocketBrushes;

        public static List<TerrainBrush> m_waterPocketBrushes;

        public static List<TerrainBrush> m_magmaPocketBrushes;

        public static List<List<TerrainBrush>> m_caveBrushesByType;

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

        public static float TGMountainsDetailFreq;

        public static int TGMountainsDetailOctaves;

        public static float TGMountainsDetailPersistence;

        public float TGRiversStrength;

        public float TGTurbulenceStrength;

        public float TGTurbulenceFreq;

        public int TGTurbulenceOctaves;

        public float TGTurbulencePersistence;

        public float TGMinTurbulence;

        public float TGTurbulenceZero;

        public static float TGSurfaceMultiplier;

        public bool TGWater;

        public bool TGExtras;

        public bool TGCavesAndPockets;

        public virtual int OceanLevel => 64 + m_worldSettings.SeaLevelOffset;

        public List<ChunkGenerationStep> ChunkGenerationStep1 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep2 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep3 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep4 = [];

        static readonly Lock s_brushLock = new();
        readonly BlockRegistrySnapshot m_registry;
        readonly BrushSet m_brushes;
        BuiltInBlocks.Indices BlockIds => m_registry.BuiltIn;

        sealed class BrushSet {
            internal List<TerrainBrush> CoalBrushes { get; } = m_coalBrushes;
            internal List<TerrainBrush> IronBrushes { get; } = m_ironBrushes;
            internal List<TerrainBrush> CopperBrushes { get; } = m_copperBrushes;
            internal List<TerrainBrush> SaltpeterBrushes { get; } = m_saltpeterBrushes;
            internal List<TerrainBrush> SulphurBrushes { get; } = m_sulphurBrushes;
            internal List<TerrainBrush> DiamondBrushes { get; } = m_diamondBrushes;
            internal List<TerrainBrush> GermaniumBrushes { get; } = m_germaniumBrushes;
            internal List<TerrainBrush> DirtPocketBrushes { get; } = m_dirtPocketBrushes;
            internal List<TerrainBrush> GravelPocketBrushes { get; } = m_gravelPocketBrushes;
            internal List<TerrainBrush> LimestonePocketBrushes { get; } = m_limestonePocketBrushes;
            internal List<TerrainBrush> SandPocketBrushes { get; } = m_sandPocketBrushes;
            internal List<TerrainBrush> BasaltPocketBrushes { get; } = m_basaltPocketBrushes;
            internal List<TerrainBrush> GranitePocketBrushes { get; } = m_granitePocketBrushes;
            internal List<TerrainBrush> ClayPocketBrushes { get; } = m_clayPocketBrushes;
            internal List<TerrainBrush> WaterPocketBrushes { get; } = m_waterPocketBrushes;
            internal List<TerrainBrush> MagmaPocketBrushes { get; } = m_magmaPocketBrushes;
            internal List<List<TerrainBrush>> CaveBrushesByType { get; } = m_caveBrushesByType;
        }

        static BrushSet InitializeBrushes(BuiltInBlocks.Indices blockIds) {
            lock (s_brushLock) {
                m_coalBrushes = [];
                m_ironBrushes = [];
                m_copperBrushes = [];
                m_saltpeterBrushes = [];
                m_sulphurBrushes = [];
                m_diamondBrushes = [];
                m_germaniumBrushes = [];
                m_dirtPocketBrushes = [];
                m_gravelPocketBrushes = [];
                m_limestonePocketBrushes = [];
                m_sandPocketBrushes = [];
                m_basaltPocketBrushes = [];
                m_granitePocketBrushes = [];
                m_clayPocketBrushes = [];
                m_waterPocketBrushes = [];
                m_magmaPocketBrushes = [];
                m_caveBrushesByType = [];
                CreateBrushes(blockIds);
                return new BrushSet();
            }
        }

        public StandardTerrainGenerator(SubsystemTerrain subsystemTerrain) {
            m_subsystemTerrain = subsystemTerrain;
            m_registry = subsystemTerrain.RuntimeServices.BlockRegistry;
            m_brushes = InitializeBrushes(BlockIds);
            m_subsystemBottomSuckerBlockBehavior = subsystemTerrain.Project.FindSubsystem<SubsystemBottomSuckerBlockBehavior>(true);
            SubsystemGameInfo subsystemGameInfo = subsystemTerrain.Project.FindSubsystem<SubsystemGameInfo>(true);
            m_worldSettings = subsystemGameInfo.WorldSettings;
            m_seed = subsystemGameInfo.WorldSeed;
            m_islandSize = m_worldSettings.TerrainGenerationMode == TerrainGenerationMode.Island ? new Vector2?(m_worldSettings.IslandSize) : null;
            Random random = new(m_seed);
            float num = m_islandSize.HasValue ? MathUtils.Min(m_islandSize.Value.X, m_islandSize.Value.Y) : float.MaxValue;
            m_oceanCorner = new Vector2(-200f, -200f);
            m_temperatureOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_humidityOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_mountainsOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            m_riversOffset = new Vector2(random.Float(-3000f, 3000f), random.Float(-3000f, 3000f));
            TGBiomeScaling = (m_worldSettings.TerrainGenerationMode == TerrainGenerationMode.Island ? 1f : 1.75f) * m_worldSettings.BiomeSize;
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
            ChunkGenerationStep1.Add(new ChunkGenerationStep(1000, chunk => GenerateSurfaceParameters(chunk, 0, 0, TerrainColumn.Size, TerrainColumn.Size)));
            ChunkGenerationStep1.Add(new ChunkGenerationStep(2000, GenerateLowerBaseSections));
            ChunkGenerationStep2.Add(new ChunkGenerationStep(2000, GenerateUpperBaseSections));
            ChunkGenerationStep3.Add(new ChunkGenerationStep(100, GenerateCaves));
            ChunkGenerationStep3.Add(new ChunkGenerationStep(200, GeneratePockets));
            ChunkGenerationStep3.Add(new ChunkGenerationStep(300, GenerateMinerals));
            ChunkGenerationStep3.Add(new ChunkGenerationStep(400, GenerateSurface));
            ChunkGenerationStep3.Add(new ChunkGenerationStep(500, PropagateFluidsDownwards));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(100, GenerateGrassAndPlants));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(200, GenerateLogs));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(300, GenerateTrees));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(400, GenerateCacti));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(500, GeneratePumpkins));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(600, GenerateKelp));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(700, GenerateSeagrass));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(800, GenerateBottomSuckers));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(900, GenerateTraps));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1000, GenerateIvy));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1100, GenerateGraves));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1200, GenerateCairns));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1300, GenerateSnowAndIce));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1400, GenerateBedrockAndAir));
            ChunkGenerationStep4.Add(new ChunkGenerationStep(1500, UpdateFluidIsTop));
            ModsManager.HookAction(
                "StandardTerrainGeneratorInitialize",
                loader => {
                    loader.StandardTerrainGeneratorInitialize(this, subsystemTerrain);
                    return false;
                }
            );
            ChunkGenerationStep1.Sort((a, b) => a.GenerateOrder.CompareTo(b.GenerateOrder));
            ChunkGenerationStep2.Sort((a, b) => a.GenerateOrder.CompareTo(b.GenerateOrder));
            ChunkGenerationStep3.Sort((a, b) => a.GenerateOrder.CompareTo(b.GenerateOrder));
            ChunkGenerationStep4.Sort((a, b) => a.GenerateOrder.CompareTo(b.GenerateOrder));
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

        public virtual void GenerateChunkContentsPass1(TerrainColumn chunk) {
            foreach (ChunkGenerationStep step in ChunkGenerationStep1) {
                CallChunkGenerationStepAction(step, chunk);
            }
        }

        public virtual void GenerateChunkContentsPass2(TerrainColumn chunk) {
            try {
                foreach (ChunkGenerationStep step in ChunkGenerationStep2) {
                    CallChunkGenerationStepAction(step, chunk);
                }
            }
            finally {
                m_preparedColumns.Remove(chunk);
            }
        }

        public virtual void GenerateChunkContentsPass3(TerrainColumn chunk) {
            foreach (ChunkGenerationStep step in ChunkGenerationStep3) {
                CallChunkGenerationStepAction(step, chunk);
            }
        }

        public virtual void GenerateChunkContentsPass4(TerrainColumn chunk) {
            foreach (ChunkGenerationStep step in ChunkGenerationStep4) {
                CallChunkGenerationStepAction(step, chunk);
            }
        }

        public virtual void CallChunkGenerationStepAction(ChunkGenerationStep step, TerrainColumn chunk) {
            try {
                if (step.ShouldGenerate) {
                    step.GenerateAction(chunk);
                }
            }
            catch (Exception e) {
                if (!step.ErrorLogged) {
                    Log.Error($"ChunkGenerationStep \"{step.Name}\" at generateOrder {step.GenerateOrder}");
                    Log.Error(e);
                }
                step.ErrorLogged = true;
            }
        }
    }
}
