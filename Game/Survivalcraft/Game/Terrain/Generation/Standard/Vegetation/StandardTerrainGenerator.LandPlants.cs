using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateGrassAndPlants(TerrainColumn chunk) => GenerateGrassAndPlants(chunk, AllBaseSections);

        // Для каждого прогона нужен исходный рельеф до размещения травы и растений.
        internal void GenerateGrassAndPlants(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            bool wholeColumn = sectionMask == AllBaseSections;
            Random random = new(m_seed + chunk.Coords.X + 3943 * chunk.Coords.Y);
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int surfaceY = chunk.CalculateTopmostCellHeight(x, z, TerrainColumn.HeightMinusOne - 1);
                    long surfaceValue = chunk.GetCellValueFast(x, surfaceY, z);
                    int contents = Terrain.ExtractContents(surfaceValue);
                    if (contents == BuiltInBlocks.Air || m_registry.Blocks[contents] is FluidBlock) {
                        continue;
                    }

                    int temperature = chunk.GetTemperatureFast(x, z);
                    int humidity = chunk.GetHumidityFast(x, z);
                    // 即使当前高度不写入，仍按原顺序消耗随机数。
                    int plantY = surfaceY + 1;
                    long plant = PlantsManager.GenerateRandomPlantValue(random, surfaceValue, temperature, humidity, plantY);
                    if (plant != BuiltInBlocks.Air && (wholeColumn || (sectionMask & (1u << (plantY >> VoxelChunk.SizeBits))) != 0)) {
                        chunk.SetCellValueFast(x, plantY, z, plant);
                    }
                    if (contents == BlockIds.Dirt && (wholeColumn || (sectionMask & (1u << (surfaceY >> VoxelChunk.SizeBits))) != 0)) {
                        chunk.SetCellValueFast(x, surfaceY, z, Terrain.MakeBlockValue(BlockIds.Grass));
                    }
                }
            }
        }

        public virtual void GenerateCacti(TerrainColumn chunk) => GenerateCacti(chunk, AllBaseSections);

        internal void GenerateCacti(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            MaskedVegetationWrites vegetation = new(chunk, sectionMask);
            Random random = new(m_seed + chunk.Coords.X + 1991 * chunk.Coords.Y);
            if (!random.Bool(0.5f)) {
                return;
            }
            int patchCount = random.Int(0, 1);
            for (int patch = 0; patch < patchCount; patch++) {
                int centerX = random.Int(3, 12);
                int centerZ = random.Int(3, 12);
                int humidity = chunk.GetHumidityFast(centerX, centerZ);
                int temperature = chunk.GetTemperatureFast(centerX, centerZ);
                if (humidity >= 6 || temperature <= 8) {
                    continue;
                }
                for (int attempt = 0; attempt < 8; attempt++) {
                    int x = centerX + random.Int(-2, 2);
                    int z = centerZ + random.Int(-2, 2);
                    for (int surfaceY = 251; surfaceY >= 0; surfaceY--) {
                        int block = vegetation.GetBlock(x, surfaceY, z);
                        if (block == BlockIds.Sand) {
                            for (int cactusY = surfaceY + 1;
                                cactusY <= surfaceY + 3
                                && vegetation.GetBlock(x + 1, cactusY, z) == BuiltInBlocks.Air
                                && vegetation.GetBlock(x - 1, cactusY, z) == BuiltInBlocks.Air
                                && vegetation.GetBlock(x, cactusY, z + 1) == BuiltInBlocks.Air
                                && vegetation.GetBlock(x, cactusY, z - 1) == BuiltInBlocks.Air;
                                cactusY++) {
                                vegetation.SetValue(x, cactusY, z, Terrain.MakeBlockValue(BlockIds.Cactus));
                            }
                            break;
                        }
                        if (block != BuiltInBlocks.Air) {
                            break;
                        }
                    }
                }
            }
        }

        public virtual void GeneratePumpkins(TerrainColumn chunk) => GeneratePumpkins(chunk, AllBaseSections);

        internal void GeneratePumpkins(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new(m_seed + x + 1495 * y);
            if (!random.Bool(0.2f)) {
                return;
            }
            Span<short> skippedTops = sectionMask == AllBaseSections ? [] : stackalloc short[TerrainColumn.Size * TerrainColumn.Size];
            skippedTops.Fill(-1);
            MaskedVegetationWrites vegetation = new(chunk, sectionMask, skippedTops);
            int num = random.Int(0, MathUtils.Max(1, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(1, 14);
                int num3 = random.Int(1, 14);
                int humidityFast = chunk.GetHumidityFast(num2, num3);
                int temperatureFast = chunk.GetTemperatureFast(num2, num3);
                if (humidityFast < 10
                    || temperatureFast <= 6) {
                    continue;
                }
                for (int j = 0; j < 5; j++) {
                    int x2 = num2 + random.Int(-1, 1);
                    int z = num3 + random.Int(-1, 1);
                    int surfaceY = vegetation.GetTop(x2, z, TerrainColumn.HeightMinusOne - 1);
                    if (vegetation.GetBlock(x2, surfaceY, z) == BlockIds.Grass) {
                        int pumpkin = random.Bool(0.25f) ? BlockIds.RottenPumpkin : BlockIds.Pumpkin;
                        vegetation.SetValue(x2, surfaceY + 1, z, Terrain.MakeBlockValue(pumpkin));
                    }
                }
            }
        }
    }
}
