using Engine;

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
