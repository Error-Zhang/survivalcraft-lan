using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateLogs(TerrainColumn chunk) {
            TerrainBrush plan = PrepareLogs(chunk);
            if (plan != null) {
                ApplyFeatureBrush(chunk, AllBaseSections, plan);
            }
        }

        internal TerrainBrush PrepareLogs(TerrainColumn chunk) {
            if (!TGExtras) {
                return null;
            }

            Point2 column = chunk.Coords;
            Point2 origin = chunk.Origin;
            Random random = new(m_seed + column.X + 3943 * column.Y);
            int humidity = CalculateHumidity(origin.X, origin.Y);
            int temperature = CalculateTemperature(origin.X, origin.Y);
            float density = MathUtils.Saturate(
                (SimplexNoise.OctavedNoise(column.X, column.Y, 0.1f, 2, 2f, 0.5f) - 0.25f) / 0.2f + (random.Bool(0.25f) ? 0.5f : 0f)
            );
            int target = density > 0.9f ? random.Int(1, 2) : density > 0.5f ? random.Int(0, 1) : 0;
            if (target == 0) {
                return null;
            }

            TerrainBrush plan = null;
            // 临时覆盖记录前面倒木的写入，供同列后续候选读取。
            Span<short> plannedTops = stackalloc short[TerrainColumn.Size * TerrainColumn.Size];
            plannedTops.Fill(-1);
            int accepted = 0;
            for (int attempt = 0; attempt < 16 && accepted < target; attempt++) {
                int x = random.Int(0, TerrainColumn.SizeMinusOne);
                int z = random.Int(0, TerrainColumn.SizeMinusOne);
                int surfaceY = GetFeatureTop(chunk, plan, plannedTops, x, z);
                if (surfaceY < 66) {
                    continue;
                }
                int support = GetFeatureBlock(chunk, plan, x, surfaceY, z);
                if (support != BlockIds.Dirt && support != BlockIds.Grass) {
                    continue;
                }

                int logY = surfaceY + 1;
                int length = random.Int(3, 7);
                Point3 direction = CellFace.FaceToPoint3(random.Int(0, 3));
                int worldX = x + origin.X;
                int worldZ = z + origin.Y;
                if (direction.X < 0 && worldX - length + 1 < 0) {
                    direction.X = -direction.X;
                }
                if (direction.X > 0 && worldX + length - 1 > TerrainColumn.SizeMinusOne) {
                    direction.X = -direction.X;
                }
                if (direction.Z < 0 && worldZ - length + 1 < 0) {
                    direction.Z = -direction.Z;
                }
                if (direction.Z > 0 && worldZ + length - 1 > TerrainColumn.SizeMinusOne) {
                    direction.Z = -direction.Z;
                }

                if (logY >= TerrainColumn.Height) {
                    continue;
                }
                bool clear = true;
                bool firstHalfSupported = false;
                bool secondHalfSupported = false;
                for (int part = 0; part < length; part++) {
                    int localX = x + direction.X * part;
                    int localZ = z + direction.Z * part;
                    if (localX <= 0 || localX >= TerrainColumn.SizeMinusOne || localZ <= 0 || localZ >= TerrainColumn.SizeMinusOne
                        || IsCollidable(localX, logY, localZ)) {
                        clear = false;
                        break;
                    }
                    if (IsCollidable(localX, logY - 1, localZ)) {
                        firstHalfSupported |= part <= length / 2;
                        secondHalfSupported |= part >= length / 2 + 1;
                    }
                }
                if (!clear || !firstHalfSupported || !secondHalfSupported) {
                    continue;
                }

                Point3 side = direction.X != 0 ? new Point3(0, 0, 1) : new Point3(1, 0, 0);
                TreeType? type = PlantsManager.GenerateRandomTreeType(
                    random, temperature + SubsystemWeather.GetTemperatureAdjustmentAtHeight(logY), humidity, logY, 2f);
                if (type is TreeType treeType) {
                    plan ??= new TerrainBrush();
                    long trunkValue = PlantsManager.GetTreeTrunkValue(treeType);
                    trunkValue = Terrain.ReplaceData(
                        trunkValue, WoodBlock.SetCutFace(Terrain.ExtractData(trunkValue), direction.X != 0 ? 1 : 0));
                    long leaves = PlantsManager.GetTreeLeavesValue(treeType);
                    for (int part = 0; part < length; part++) {
                        int localX = x + direction.X * part;
                        int localZ = z + direction.Z * part;
                        WriteFeatureCell(plan, plannedTops, localX, logY, localZ, trunkValue);
                        if (part <= length / 2) {
                            continue;
                        }
                        if (random.Bool(0.5f) && !IsCollidable(localX + side.X, logY, localZ + side.Z)) {
                            WriteFeatureCell(plan, plannedTops, localX + side.X, logY, localZ + side.Z, leaves);
                        }
                        if (random.Bool(0.05f) && !IsCollidable(localX + side.X, logY, localZ + side.Z)) {
                            WriteFeatureCell(plan, plannedTops, localX + side.X, logY, localZ + side.Z, trunkValue);
                        }
                        if (random.Bool(0.5f) && !IsCollidable(localX - side.X, logY, localZ - side.Z)) {
                            WriteFeatureCell(plan, plannedTops, localX - side.X, logY, localZ - side.Z, leaves);
                        }
                        if (random.Bool(0.05f) && !IsCollidable(localX - side.X, logY, localZ - side.Z)) {
                            WriteFeatureCell(plan, plannedTops, localX - side.X, logY, localZ - side.Z, trunkValue);
                        }
                        if (random.Bool(0.5f) && logY < TerrainColumn.HeightMinusOne && !IsCollidable(localX, logY + 1, localZ)) {
                            WriteFeatureCell(plan, plannedTops, localX, logY + 1, localZ, leaves);
                        }
                    }
                }
                accepted++;
            }

            plan?.Compile();
            return plan;

            bool IsCollidable(int x, int y, int z) =>
                m_registry.Blocks[GetFeatureBlock(chunk, plan, x, y, z)].Properties.Physics.IsCollidable;
        }

        static int GetFeatureTop(TerrainColumn chunk, TerrainBrush plan, ReadOnlySpan<short> plannedTops, int x, int z) {
            int top = chunk.CalculateTopmostCellHeight(x, z);
            if (plan == null) {
                return top;
            }
            top = Math.Max(top, plannedTops[x + z * TerrainColumn.Size]);
            while (top > 0 && GetFeatureBlock(chunk, plan, x, top, z) == BuiltInBlocks.Air) {
                top--;
            }
            return top;
        }

        static int GetFeatureBlock(TerrainColumn chunk, TerrainBrush plan, int x, int y, int z) =>
            Terrain.ExtractContents(plan?.GetValue(x, y - FeatureBrushOriginY, z) ?? chunk.GetCellValueFast(x, y, z));

        static void WriteFeatureCell(TerrainBrush plan, Span<short> plannedTops, int x, int y, int z, long value) {
            // 刷子使用有符号字节表示相对坐标，居中后覆盖地形的全部高度。
            plan.AddCell(x, y - FeatureBrushOriginY, z, value);
            int shaft = x + z * TerrainColumn.Size;
            plannedTops[shaft] = (short)Math.Max(plannedTops[shaft], y);
        }

        internal static void ApplyFeatureBrush(TerrainColumn chunk, uint sectionMask, TerrainBrush plan) {
            if (sectionMask == AllBaseSections) {
                plan.PaintFast(chunk, chunk.Origin.X, FeatureBrushOriginY, chunk.Origin.Y);
                return;
            }
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                if ((sectionMask & (1u << sectionY)) != 0) {
                    int bottomY = sectionY * TerrainColumn.SliceHeight;
                    plan.PaintFast(chunk, chunk.Origin.X, FeatureBrushOriginY, chunk.Origin.Y, bottomY, bottomY + TerrainColumn.SliceHeight);
                }
            }
        }

        public virtual void GenerateTrees(TerrainColumn chunk) {
            TerrainBrush plan = PrepareTrees(chunk);
            if (plan != null) {
                ApplyFeatureBrush(chunk, AllBaseSections, plan);
            }
        }

        internal TerrainBrush PrepareTrees(TerrainColumn chunk) {
            if (!TGExtras) {
                return null;
            }
            Point2 coordinates = chunk.Coords;
            Point2 origin = chunk.Origin;
            Random random = new(m_seed + coordinates.X + 3943 * coordinates.Y);
            int humidity = CalculateHumidity(origin.X, origin.Y);
            int temperature = CalculateTemperature(origin.X, origin.Y);
            int target = (int)(6f * CalculateForestDensity(origin.X, origin.Y));
            if (target <= 0) {
                return null;
            }

            TerrainBrush plan = null;
            Span<short> plannedTops = stackalloc short[TerrainColumn.Size * TerrainColumn.Size];
            plannedTops.Fill(-1);
            int accepted = 0;
            for (int attempt = 0; attempt < 36 && accepted < target; attempt++) {
                int x = random.Int(2, 13);
                int z = random.Int(2, 13);
                int surfaceY = GetFeatureTop(chunk, plan, plannedTops, x, z);
                if (surfaceY < 66 || surfaceY >= TerrainColumn.HeightMinusOne) {
                    continue;
                }
                int surface = GetFeatureBlock(chunk, plan, x, surfaceY, z);
                if (surface != BlockIds.Dirt && surface != BlockIds.Grass) {
                    continue;
                }
                int y = surfaceY + 1;
                if (IsCollidable(x + 1, y, z) || IsCollidable(x - 1, y, z)
                    || IsCollidable(x, y, z + 1) || IsCollidable(x, y, z - 1)) {
                    continue;
                }

                TreeType? type = PlantsManager.GenerateRandomTreeType(
                    random, temperature + SubsystemWeather.GetTemperatureAdjustmentAtHeight(y), humidity, y);
                if (type is TreeType treeType) {
                    ReadOnlyList<TerrainBrush> brushes = PlantsManager.GetTreeBrushes(treeType);
                    TerrainBrush treeBrush = brushes[random.Int(brushes.Count)];
                    foreach (TerrainBrush.Cell cell in treeBrush.Cells) {
                        int localX = x + cell.X;
                        int localY = y + cell.Y;
                        int localZ = z + cell.Z;
                        if (unchecked((uint)localX) < TerrainColumn.Size && unchecked((uint)localY) < TerrainColumn.Height
                            && unchecked((uint)localZ) < TerrainColumn.Size) {
                            plan ??= new TerrainBrush();
                            WriteFeatureCell(plan, plannedTops, localX, localY, localZ, cell.Value);
                        }
                    }
                }
                accepted++;
            }
            plan?.Compile();
            return plan;

            bool IsCollidable(int x, int y, int z) =>
                m_registry.Blocks[GetFeatureBlock(chunk, plan, x, y, z)].Properties.Physics.IsCollidable;
        }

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

        public virtual void GenerateCacti(TerrainColumn chunk) => GenerateCacti(chunk, AllBaseSections);

        internal void GenerateCacti(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            MaskedVegetationWrites vegetation = new(chunk, sectionMask);
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new(m_seed + x + 1991 * y);
            if (!random.Bool(0.5f)) {
                return;
            }
            int num = random.Int(0, MathUtils.Max(1, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(3, 12);
                int num3 = random.Int(3, 12);
                int humidityFast = chunk.GetHumidityFast(num2, num3);
                int temperatureFast = chunk.GetTemperatureFast(num2, num3);
                if (humidityFast >= 6
                    || temperatureFast <= 8) {
                    continue;
                }
                for (int j = 0; j < 8; j++) {
                    int num4 = num2 + random.Int(-2, 2);
                    int num5 = num3 + random.Int(-2, 2);
                    for (int num6 = 251; num6 >= 0; num6--) {
                        switch (vegetation.GetBlock(num4, num6, num5)) {
                            case int blockIndex when blockIndex == BlockIds.Sand: {
                                    for (int k = num6 + 1;
                                        k <= num6 + 3
                                        && vegetation.GetBlock(num4 + 1, k, num5) == BuiltInBlocks.Air
                                        && vegetation.GetBlock(num4 - 1, k, num5) == BuiltInBlocks.Air
                                        && vegetation.GetBlock(num4, k, num5 + 1) == BuiltInBlocks.Air
                                        && vegetation.GetBlock(num4, k, num5 - 1) == BuiltInBlocks.Air;
                                        k++) {
                                        vegetation.SetValue(num4, k, num5, Terrain.MakeBlockValue(BlockIds.Cactus));
                                    }
                                    break;
                                }
                            case int blockIndex when blockIndex == BuiltInBlocks.Air: continue;
                        }
                        break;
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

        ref struct MaskedVegetationWrites {
            readonly TerrainColumn m_column;
            readonly uint m_sectionMask;
            readonly Span<short> m_skippedTops;
            TerrainBrush m_skipped;

            public MaskedVegetationWrites(TerrainColumn column, uint sectionMask, Span<short> skippedTops = default) {
                m_column = column;
                m_sectionMask = sectionMask;
                m_skippedTops = skippedTops;
                m_skipped = null;
            }

            public long GetValue(int x, int y, int z) =>
                m_skipped?.GetValue(x, y - FeatureBrushOriginY, z) ?? m_column.GetCellValueFast(x, y, z);

            public int GetBlock(int x, int y, int z) => Terrain.ExtractContents(GetValue(x, y, z));

            public int GetTop(int x, int z, int maximumY) {
                int top = m_column.CalculateTopmostCellHeight(x, z, maximumY);
                if (m_skipped != null) {
                    top = Math.Max(top, Math.Min(maximumY, m_skippedTops[x + z * TerrainColumn.Size]));
                    while (top > 0 && GetBlock(x, top, z) == BuiltInBlocks.Air) {
                        top--;
                    }
                }
                return top;
            }

            public void SetValue(int x, int y, int z, long value) {
                if ((m_sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                    m_column.SetCellValueFast(x, y, z, value);
                    return;
                }
                // 后续种植仍会读取先前写入的方块，即使所在区段未选中。
                (m_skipped ??= new()).AddCell(x, y - FeatureBrushOriginY, z, value);
                if (!m_skippedTops.IsEmpty) {
                    int shaft = x + z * TerrainColumn.Size;
                    m_skippedTops[shaft] = (short)Math.Max(m_skippedTops[shaft], y);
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

        public virtual void GenerateIvy(TerrainColumn chunk) {
            TerrainBrush plan = PrepareIvy(chunk);
            if (plan != null) {
                ApplyFeatureBrush(chunk, AllBaseSections, plan);
            }
        }

        internal TerrainBrush PrepareIvy(TerrainColumn chunk) {
            if (!TGExtras) {
                return null;
            }
            TerrainBrush plan = null;
            Span<short> plannedTops = stackalloc short[TerrainColumn.Size * TerrainColumn.Size];
            plannedTops.Fill(-1);
            Random random = new(m_seed + chunk.Coords.X + 2191 * chunk.Coords.Y);
            int num = random.Int(0, MathUtils.Max(12, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(4, 11);
                int num3 = random.Int(4, 11);
                int humidityFast = chunk.GetHumidityFast(num2, num3);
                int temperatureFast = chunk.GetTemperatureFast(num2, num3);
                if (humidityFast < 10
                    || temperatureFast < 10) {
                    continue;
                }
                int num4 = GetFeatureTop(chunk, plan, plannedTops, num2, num3);
                for (int j = 0; j < 100; j++) {
                    int num5 = num2 + random.Int(-3, 3);
                    int num6 = Math.Clamp(num4 + random.Int(-12, 1), 1, 255);
                    int num7 = num3 + random.Int(-3, 3);
                    switch (GetFeatureBlock(chunk, plan, num5, num6, num7)) {
                        case int blockIndex when blockIndex == BlockIds.Dirt || blockIndex == BlockIds.Granite || blockIndex == BlockIds.Grass || blockIndex == BlockIds.OakWood || blockIndex == BlockIds.OakLeaves || blockIndex == BlockIds.Limestone || blockIndex == BlockIds.Basalt: {
                                int num8 = random.Int(0, 3);
                                for (int k = 0; k < 4; k++) {
                                    int face = (k + num8) % 4;
                                    Point3 point = CellFace.FaceToPoint3(face);
                                    if (GetFeatureBlock(chunk, plan, num5 + point.X, num6, num7 + point.Z) != BuiltInBlocks.Air) {
                                        continue;
                                    }
                                    int num9 = num6 - 1;
                                    while (num9 >= 1
                                        && GetFeatureBlock(chunk, plan, num5 + point.X, num9, num7 + point.Z) == BuiltInBlocks.Air
                                        && GetFeatureBlock(chunk, plan, num5, num9, num7) != BuiltInBlocks.Air) {
                                        num9--;
                                    }
                                    if (GetFeatureBlock(chunk, plan, num5 + point.X, num9, num7 + point.Z) != BuiltInBlocks.Air) {
                                        break;
                                    }
                                    num9++;
                                    long value = Terrain.MakeBlockValue(BlockIds.Ivy, 0, IvyBlock.SetFace(0, CellFace.OppositeFace(face)));
                                    while (num9 >= 1
                                        && GetFeatureBlock(chunk, plan, num5 + point.X, num9, num7 + point.Z) == BuiltInBlocks.Air) {
                                        plan ??= new TerrainBrush();
                                        WriteFeatureCell(plan, plannedTops, num5 + point.X, num9, num7 + point.Z, value);
                                        if (IvyBlock.IsGrowthStopCell(num5 + point.X, num9, num7 + point.Z)) {
                                            break;
                                        }
                                        num9--;
                                    }
                                    break;
                                }
                                break;
                            }
                    }
                }
            }
            plan?.Compile();
            return plan;
        }
    }
}
