using Engine;

namespace Game {
    public partial class StandardTerrainGenerator {
        public List<ChunkGenerationStep> ChunkGenerationStep1 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep2 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep3 = [];
        public List<ChunkGenerationStep> ChunkGenerationStep4 = [];

        void InitializeGenerationPipeline(SubsystemTerrain subsystemTerrain) {
            ChunkGenerationStep1.Add(new ChunkGenerationStep(1000, chunk => GenerateSurfaceParameters(chunk, 0, 0, TerrainColumn.Size, TerrainColumn.Size), nameof(GenerateSurfaceParameters)));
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
            SortGenerationSteps(ChunkGenerationStep1);
            SortGenerationSteps(ChunkGenerationStep2);
            SortGenerationSteps(ChunkGenerationStep3);
            SortGenerationSteps(ChunkGenerationStep4);
        }

        static void SortGenerationSteps(List<ChunkGenerationStep> steps) {
            // 同一阶段内相同顺序值的步骤保留注册顺序。
            ChunkGenerationStep[] ordered = steps.OrderBy(static step => step.GenerateOrder).ToArray();
            steps.Clear();
            steps.AddRange(ordered);
        }

        public virtual void GenerateChunkContentsPass1(TerrainColumn chunk) => RunGenerationPass(ChunkGenerationStep1, chunk);

        public virtual void GenerateChunkContentsPass2(TerrainColumn chunk) {
            try {
                RunGenerationPass(ChunkGenerationStep2, chunk);
            }
            finally {
                m_preparedColumns.Remove(chunk);
            }
        }

        public virtual void GenerateChunkContentsPass3(TerrainColumn chunk) => RunGenerationPass(ChunkGenerationStep3, chunk);

        public virtual void GenerateChunkContentsPass4(TerrainColumn chunk) => RunGenerationPass(ChunkGenerationStep4, chunk);

        void RunGenerationPass(List<ChunkGenerationStep> steps, TerrainColumn chunk) {
            foreach (ChunkGenerationStep step in steps) {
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
