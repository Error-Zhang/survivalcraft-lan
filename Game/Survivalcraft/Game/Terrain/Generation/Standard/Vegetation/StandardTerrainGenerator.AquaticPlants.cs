using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateKelp(TerrainColumn chunk) => GenerateKelp(chunk, AllBaseSections);

        internal void GenerateKelp(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            MaskedVegetationWrites vegetation = new(chunk, sectionMask);
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new(0);
            float num = 0f;
            for (int i = 0; i < 9; i++) {
                int num2 = i % 3 - 1;
                int num3 = i / 3 - 1;
                random.Seed(m_seed + x + num2 + 850 * (y + num3));
                if (random.Bool(0.2f)) {
                    num = MathUtils.Max(num, 0.025f);
                    if (i == 4) {
                        num = MathUtils.Max(num, 0.1f);
                    }
                }
            }
            if (num == 0f) {
                return;
            }
            random.Seed(m_seed + x + 850 * y);
            int num4 = random.Int(0, MathUtils.Max((int)(256f * num), 1));
            for (int j = 0; j < num4; j++) {
                int num5 = random.Int(2, 13);
                int num6 = random.Int(2, 13);
                int num7 = num5 + chunk.Origin.X;
                int num8 = num6 + chunk.Origin.Y;
                int num9 = random.Int(10, 26);
                int num10 = 6;
                bool flag = true;
                if (CalculateOceanShoreDistance(num7, num8) > 5f) {
                    num10 = 4;
                    flag = false;
                }
                if (num9 <= 0) {
                    continue;
                }
                for (int k = 0; k < num9; k++) {
                    int x2 = num5 + random.Int(-2, 2);
                    int z = num6 + random.Int(-2, 2);
                    int num11 = 0;
                    int waterSearchTop = chunk.CalculateTopmostCellHeight(x2, z, TerrainColumn.HeightMinusOne - 1);
                    for (int num12 = waterSearchTop; num12 >= 0; num12--) {
                        int num13 = vegetation.GetBlock(x2, num12, z);
                        Block block = m_registry.Blocks[num13];
                        if (num13 != BuiltInBlocks.Air) {
                            if (!(block is WaterBlock)) {
                                if ((num13 == BlockIds.Dirt || num13 == BlockIds.Sand || num13 == BlockIds.Clay)
                                    && num11 >= 2) {
                                    int num14 = flag ? random.Int(num11 - 2, num11 - 1) : random.Int(num11 - 1, num11);
                                    for (int l = 0; l < num14; l++) {
                                        vegetation.SetValue(x2, num12 + 1 + l, z, Terrain.MakeBlockValue(BlockIds.Kelp));
                                    }
                                }
                                break;
                            }
                            num11++;
                            if (num11 > num10) {
                                break;
                            }
                        }
                    }
                }
            }
        }

        public virtual void GenerateSeagrass(TerrainColumn chunk) => GenerateSeagrass(chunk, AllBaseSections);

        internal void GenerateSeagrass(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            bool wholeColumn = sectionMask == AllBaseSections;
            TerrainBrush skippedWrites = null;
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new(m_seed + x + 378 * y);
            for (int i = 0; i < 6; i++) {
                int num = random.Int(1, 14);
                int num2 = random.Int(1, 14);
                int num3 = chunk.Origin.X + num;
                int num4 = chunk.Origin.Y + num2;
                bool flag = CalculateOceanShoreDistance(num3, num4) < 10f;
                int num5 = random.Int(1, 3);
                for (int j = 0; j < num5; j++) {
                    int x2 = num + random.Int(-1, 1);
                    int z = num2 + random.Int(-1, 1);
                    int num6 = 0;
                    int waterSearchTop = chunk.CalculateTopmostCellHeight(x2, z, TerrainColumn.HeightMinusOne - 1);
                    for (int num7 = waterSearchTop; num7 >= 0; num7--) {
                        int num8 = GetFeatureBlock(chunk, skippedWrites, x2, num7, z);
                        switch (num8) {
                            case int blockIndex when blockIndex == BlockIds.Water:
                                num6++;
                                if (num6 <= 16) {
                                    continue;
                                }
                                break;
                            default:
                                if (num6 > 1
                                    && (num8 == BlockIds.Dirt || num8 == BlockIds.Sand || num8 == BlockIds.Clay || num8 == BlockIds.Granite)) {
                                    int x3 = !random.Bool(0.1f) ? 1 : 2;
                                    x3 = flag ? MathUtils.Min(x3, num6 - 1) : MathUtils.Min(x3, num6);
                                    long value = Terrain.MakeBlockValue(BlockIds.Seagrass);
                                    for (int k = 0; k < x3; k++) {
                                        int plantY = num7 + 1 + k;
                                        if (wholeColumn || (sectionMask & (1u << (plantY >> VoxelChunk.SizeBits))) != 0) {
                                            chunk.SetCellValueFast(x2, plantY, z, value);
                                        }
                                        else {
                                            // 同一竖列可能再次被抽中，仍要读到先前放置的海草。
                                            (skippedWrites ??= new()).AddCell(x2, plantY - FeatureBrushOriginY, z, value);
                                        }
                                    }
                                }
                                break;
                            case int blockIndex when blockIndex == BuiltInBlocks.Air: continue;
                        }
                        break;
                    }
                }
            }
        }

        public virtual void GenerateBottomSuckers(TerrainColumn chunk) => GenerateBottomSuckers(chunk, AllBaseSections);

        internal void GenerateBottomSuckers(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            MaskedVegetationWrites vegetation = new(chunk, sectionMask);
            Random random = new(m_seed + chunk.Coords.X + 2210 * chunk.Coords.Y);
            for (int i = 0; i < 16; i++) {
                for (int j = 0; j < 16; j++) {
                    if (!random.Bool(0.2f)) {
                        continue;
                    }
                    int num = chunk.Origin.X + i;
                    int num2 = chunk.Origin.Y + j;
                    int temperatureFast = chunk.GetTemperatureFast(i, j);
                    if (CalculateOceanShoreDistance(num, num2) > 10f) {
                        continue;
                    }
                    int num3 = 0;
                    int waterSearchTop = chunk.CalculateTopmostCellHeight(i, j, TerrainColumn.HeightMinusOne - 1);
                    for (int num4 = waterSearchTop; num4 >= 0; num4--) {
                        if (vegetation.GetBlock(i, num4, j) == BlockIds.Water) {
                            num3++;
                            int face = random.Int(0, 5);
                            Point3 point = CellFace.FaceToPoint3(face);
                            if (i + point.X >= 0
                                && i + point.X < 16
                                && num4 + point.Y >= 0
                                && num4 + point.Y < 254
                                && j + point.Z >= 0
                                && j + point.Z < 16) {
                                long cellValueFast = vegetation.GetValue(i + point.X, num4 + point.Y, j + point.Z);
                                if (m_subsystemBottomSuckerBlockBehavior.IsSupport(cellValueFast, CellFace.OppositeFace(face))) {
                                    int num5 = BuiltInBlocks.Air;
                                    float num6 = 0.6f;
                                    float num7 = 0.4f;
                                    if (temperatureFast < 8) {
                                        num6 = 0.9f;
                                        num7 = 0.1f;
                                    }
                                    if (num3 > 6) {
                                        num6 *= 0.25f;
                                    }
                                    if (num3 > 12) {
                                        num7 *= 0.5f;
                                    }
                                    if (num3 < 4) {
                                        num7 *= 0.5f;
                                    }
                                    if (num4 < 45) {
                                        num6 *= 0.1f;
                                        num7 *= 0.1f;
                                    }
                                    float num8 = random.Float(0f, 1f);
                                    num8 -= num6;
                                    if ( /*num5 == 0 && */num8 < 0f) {
                                        num5 = BlockIds.SeaUrchin;
                                    }
                                    num8 -= num7;
                                    if (num5 == BuiltInBlocks.Air
                                        && num8 < 0f) {
                                        num5 = BlockIds.Starfish;
                                    }
                                    if (num5 != BuiltInBlocks.Air) {
                                        int face2 = random.Int(0, 3);
                                        int data = BottomSuckerBlock.SetFace(BottomSuckerBlock.SetSubvariant(0, face2), CellFace.OppositeFace(face));
                                        long value = Terrain.MakeBlockValue(num5, 0, data);
                                        vegetation.SetValue(i, num4, j, value);
                                    }
                                }
                            }
                        }
                        else {
                            num3 = 0;
                        }
                    }
                }
            }
        }
    }
}
