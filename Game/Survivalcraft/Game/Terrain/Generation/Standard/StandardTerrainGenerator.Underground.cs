using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateMinerals(TerrainColumn chunk) => GenerateMinerals(chunk, AllBaseSections);

        internal void GenerateMinerals(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGCavesAndPockets || sectionMask == 0) {
                return;
            }
            Span<(int MinY, int MaxY)> bands = stackalloc (int, int)[TerrainColumn.SlicesCount];
            int bandCount = CollectUndergroundHeightBands(sectionMask, bands);
            EmitMinerals(new UndergroundPlacementTarget(chunk, bands[..bandCount]), chunk.Coords);
        }

        void EmitMinerals(UndergroundPlacementTarget target, Point2 coordinates) {
            int x = coordinates.X;
            int y = coordinates.Y;
            for (int i = x - 1; i <= x + 1; i++) {
                for (int j = y - 1; j <= y + 1; j++) {
                    Random random = new(m_seed + i + 119 * j);
                    int num = random.Int(0, 10);
                    for (int k = 0; k < num; k++) {
                        random.Int(0, 1);
                    }
                    float num2 = CalculateMountainRangeFactor(i * 16, j * 16);
                    int num3 = (int)(5f + 3f * num2 * SimplexNoise.OctavedNoise(i, j, 0.33f, 1, 1f, 1f));
                    for (int l = 0; l < num3; l++) {
                        int x2 = i * 16 + random.Int(0, 15);
                        int y2 = random.Int(5, 200);
                        int z = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.CoalBrushes[random.Int(0, m_brushes.CoalBrushes.Count - 1)], x2, y2, z, BlockIds.Granite);
                    }
                    int num4 = (int)(6f + 2f * num2 * SimplexNoise.OctavedNoise(i + 1211, j + 396, 0.33f, 1, 1f, 1f));
                    for (int m = 0; m < num4; m++) {
                        int x3 = i * 16 + random.Int(0, 15);
                        int y3 = random.Int(20, 65);
                        int z2 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.CopperBrushes[random.Int(0, m_brushes.CopperBrushes.Count - 1)], x3, y3, z2, BlockIds.Granite);
                    }
                    int num5 = (int)(5f + 2f * num2 * SimplexNoise.OctavedNoise(i + 713, j + 211, 0.33f, 1, 1f, 1f));
                    for (int n = 0; n < num5; n++) {
                        int x4 = i * 16 + random.Int(0, 15);
                        int y4 = random.Int(2, 40);
                        int z3 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.IronBrushes[random.Int(0, m_brushes.IronBrushes.Count - 1)], x4, y4, z3, BlockIds.Basalt);
                    }
                    int num6 = (int)(3f + 3f * num2 * SimplexNoise.OctavedNoise(i + 915, j + 272, 0.33f, 1, 1f, 1f));
                    for (int num7 = 0; num7 < num6; num7++) {
                        int x5 = i * 16 + random.Int(0, 15);
                        int y5 = random.Int(50, 90);
                        int z4 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SaltpeterBrushes[random.Int(0, m_brushes.SaltpeterBrushes.Count - 1)], x5, y5, z4, BlockIds.Sandstone);
                    }
                    int num8 = (int)(3f + 2f * num2 * SimplexNoise.OctavedNoise(i + 711, j + 1194, 0.33f, 1, 1f, 1f));
                    for (int num9 = 0; num9 < num8; num9++) {
                        int x6 = i * 16 + random.Int(0, 15);
                        int y6 = random.Int(2, 40);
                        int z5 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SulphurBrushes[random.Int(0, m_brushes.SulphurBrushes.Count - 1)], x6, y6, z5, BlockIds.Basalt);
                    }
                    int num10 = (int)(0.5f + 2f * num2 * SimplexNoise.OctavedNoise(i + 432, j + 907, 0.33f, 1, 1f, 1f));
                    for (int num11 = 0; num11 < num10; num11++) {
                        int x7 = i * 16 + random.Int(0, 15);
                        int y7 = random.Int(2, 15);
                        int z6 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.DiamondBrushes[random.Int(0, m_brushes.DiamondBrushes.Count - 1)], x7, y7, z6, BlockIds.Basalt);
                    }
                    int num12 = (int)(3f + 2f * num2 * SimplexNoise.OctavedNoise(i + 799, j + 131, 0.33f, 1, 1f, 1f));
                    for (int num13 = 0; num13 < num12; num13++) {
                        int x8 = i * 16 + random.Int(0, 15);
                        int y8 = random.Int(2, 50);
                        int z7 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GermaniumBrushes[random.Int(0, m_brushes.GermaniumBrushes.Count - 1)], x8, y8, z7, BlockIds.Basalt);
                    }
                }
            }
        }

        public virtual void GeneratePockets(TerrainColumn chunk) => GeneratePockets(chunk, AllBaseSections);

        internal void GeneratePockets(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGCavesAndPockets || sectionMask == 0) {
                return;
            }
            Span<(int MinY, int MaxY)> bands = stackalloc (int, int)[TerrainColumn.SlicesCount];
            int bandCount = CollectUndergroundHeightBands(sectionMask, bands);
            EmitPockets(new UndergroundPlacementTarget(chunk, bands[..bandCount]), chunk.Coords);
        }

        static int CollectUndergroundHeightBands(uint sectionMask, Span<(int MinY, int MaxY)> bands) {
            int bandCount = 0;
            for (int firstSection = 0; firstSection < TerrainColumn.SlicesCount;) {
                if ((sectionMask & (1u << firstSection)) == 0) {
                    firstSection++;
                    continue;
                }
                int endSection = firstSection + 1;
                while (endSection < TerrainColumn.SlicesCount && (sectionMask & (1u << endSection)) != 0) {
                    endSection++;
                }
                bands[bandCount++] = (firstSection * TerrainColumn.SliceHeight, endSection * TerrainColumn.SliceHeight);
                firstSection = endSection;
            }
            return bandCount;
        }

        readonly ref struct UndergroundPlacementTarget {
            readonly TerrainColumn m_column;
            readonly ReadOnlySpan<(int MinY, int MaxY)> m_bands;

            public UndergroundPlacementTarget(TerrainColumn column, ReadOnlySpan<(int MinY, int MaxY)> bands) {
                m_column = column;
                m_bands = bands;
            }

            public void Place(TerrainBrush brush, int x, int y, int z, long? onlyInValue = null) {
                // 先选定刷子，再裁切高度，确保每个区段保持原有的随机顺序。
                foreach ((int minY, int maxY) in m_bands) {
                    if (onlyInValue is long value) {
                        brush.PaintFastSelective(m_column, x, y, z, value, minY, maxY);
                    }
                    else {
                        brush.PaintFast(m_column, x, y, z, minY, maxY);
                    }
                }
            }

            public void PlaceAvoidingWater(TerrainBrush brush, int x, int y, int z, int waterContents, scoped ref CaveWaterBoundary boundary) {
                foreach ((int minY, int maxY) in m_bands) {
                    brush.PaintFastAvoidWater(m_column, x, y, z, waterContents, minY, maxY, ref boundary);
                }
            }
        }

        void EmitPockets(UndergroundPlacementTarget target, Point2 coordinates) {
            for (int i = -1; i <= 1; i++) {
                for (int j = -1; j <= 1; j++) {
                    int num = i + coordinates.X;
                    int num2 = j + coordinates.Y;
                    Random random = new(m_seed + num + 71 * num2);
                    int num3 = random.Int(0, 10);
                    for (int k = 0; k < num3; k++) {
                        random.Int(0, 1);
                    }
                    float num4 = CalculateMountainRangeFactor(num * 16, num2 * 16);
                    for (int l = 0; l < 5; l++) {
                        int x = num * 16 + random.Int(0, 15);
                        int y = random.Int(50, 150);
                        int z = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.DirtPocketBrushes[random.Int(0, m_brushes.DirtPocketBrushes.Count - 1)], x, y, z, BlockIds.Granite);
                    }
                    for (int m = 0; m < 20; m++) {
                        int x2 = num * 16 + random.Int(0, 15);
                        int y2 = random.Int(20, 120);
                        int z2 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GravelPocketBrushes[random.Int(0, m_brushes.GravelPocketBrushes.Count - 1)], x2, y2, z2, BlockIds.Granite);
                    }
                    for (int n = 0; n < 5; n++) {
                        int x3 = num * 16 + random.Int(0, 15);
                        int y3 = random.Int(10, 200);
                        int z3 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.LimestonePocketBrushes[random.Int(0, m_brushes.LimestonePocketBrushes.Count - 1)], x3, y3, z3, BlockIds.Granite);
                    }
                    for (int num5 = 0; num5 < 1; num5++) {
                        int x4 = num * 16 + random.Int(0, 15);
                        int y4 = random.Int(50, 70);
                        int z4 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.ClayPocketBrushes[random.Int(0, m_brushes.ClayPocketBrushes.Count - 1)], x4, y4, z4, BlockIds.Granite);
                    }
                    for (int num6 = 0; num6 < 20; num6++) {
                        int x5 = num * 16 + random.Int(0, 15);
                        int y5 = random.Int(20, 120);
                        int z5 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SandPocketBrushes[random.Int(0, m_brushes.SandPocketBrushes.Count - 1)], x5, y5, z5, BlockIds.Sandstone);
                    }
                    for (int num7 = 0; num7 < 4; num7++) {
                        int x6 = num * 16 + random.Int(0, 15);
                        int y6 = random.Int(40, 60);
                        int z6 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.BasaltPocketBrushes[random.Int(0, m_brushes.BasaltPocketBrushes.Count - 1)], x6, y6, z6, BlockIds.Sandstone);
                    }
                    for (int num8 = 0; num8 < 3; num8++) {
                        int x7 = num * 16 + random.Int(0, 15);
                        int y7 = random.Int(20, 40);
                        int z7 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.BasaltPocketBrushes[random.Int(0, m_brushes.BasaltPocketBrushes.Count - 1)], x7, y7, z7, BlockIds.Granite);
                    }
                    for (int num9 = 0; num9 < 6; num9++) {
                        int x8 = num * 16 + random.Int(0, 15);
                        int y8 = random.Int(4, 50);
                        int z8 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GranitePocketBrushes[random.Int(0, m_brushes.GranitePocketBrushes.Count - 1)], x8, y8, z8, BlockIds.Basalt);
                    }
                    for (int num10 = 0; num10 < 20; num10++) {
                        int x9 = num * 16 + random.Int(0, 15);
                        int y9 = random.Int(4, 120);
                        int z9 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GravelPocketBrushes[random.Int(0, m_brushes.GravelPocketBrushes.Count - 1)], x9, y9, z9, BlockIds.Basalt);
                    }
                    if (random.Bool(0.02f + 0.01f * num4)) {
                        int num11 = num * 16;
                        int num12 = random.Int(40, 60);
                        int num13 = num2 * 16;
                        int num14 = random.Int(1, 3);
                        for (int num15 = 0; num15 < num14; num15++) {
                            Vector2 vector = random.Vector2(7f);
                            int num16 = 8 + (int)MathF.Round(vector.X);
                            int num17 = 0;
                            int num18 = 8 + (int)MathF.Round(vector.Y);
                            target.Place(m_brushes.WaterPocketBrushes[random.Int(0, m_brushes.WaterPocketBrushes.Count - 1)],
                                num11 + num16, num12 + num17, num13 + num18);
                        }
                    }
                    if (random.Bool(0.06f + 0.05f * num4)) {
                        int num19 = num * 16;
                        int num20 = random.Int(15, 42);
                        int num21 = num2 * 16;
                        int num22 = random.Int(1, 2);
                        for (int num23 = 0; num23 < num22; num23++) {
                            Vector2 vector2 = random.Vector2(7f);
                            int num24 = 8 + (int)MathF.Round(vector2.X);
                            int num25 = random.Int(0, 1);
                            int num26 = 8 + (int)MathF.Round(vector2.Y);
                            target.Place(m_brushes.MagmaPocketBrushes[random.Int(0, m_brushes.MagmaPocketBrushes.Count - 1)],
                                num19 + num24, num20 + num25, num21 + num26);
                        }
                    }
                }
            }
        }

        public virtual void GenerateCaves(TerrainColumn chunk) => TryGenerateCaves(chunk, AllBaseSections);

        // 掩码只裁切写入。当前列须保留洞穴阶段的水体数据，邻接面按天然地形计算。
        internal bool TryGenerateCaves(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGCavesAndPockets || sectionMask == 0) {
                return true;
            }
            int waterContents = BlockIds.Water;
            if (sectionMask != AllBaseSections && CaveBrushesWriteWater(waterContents)) {
                return false;
            }
            Span<(int MinY, int MaxY)> bands = stackalloc (int, int)[TerrainColumn.SlicesCount];
            int bandCount = CollectUndergroundHeightBands(sectionMask, bands);
            Span<ulong> waterFaces = stackalloc ulong[CaveWaterBoundary.FaceCount * CaveWaterBoundary.WordsPerFace];
            CaveWaterBoundary boundary = new(waterFaces, m_sampleCaveWaterFace, OceanLevel);
            EmitCaves(new UndergroundPlacementTarget(chunk, bands[..bandCount]), chunk.Coords, waterContents, ref boundary);
            return true;
        }

        bool CaveBrushesWriteWater(int waterContents) {
            // 刷子不会挖掉已有水体。自定义刷子若能新增水体，后续刷子就可能依赖上一次写入。
            foreach (List<TerrainBrush> brushes in m_brushes.CaveBrushesByType) {
                foreach (TerrainBrush brush in brushes) {
                    foreach (TerrainBrush.Cell cell in brush.Cells) {
                        if (Terrain.ExtractContents(cell.Value) == waterContents) {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        struct CaveBranch(Vector3 position, Vector3 direction, int brushType, int length) {
            public Vector3 Position = position;
            public Vector3 Direction = direction;
            public int BrushType = brushType;
            public readonly int Length = length;
            public int StepsTaken;
        }

        void EmitCaves(UndergroundPlacementTarget target, Point2 coordinates, int waterContents, scoped ref CaveWaterBoundary boundary) {
            const int maximumBranches = 12;
            Span<CaveBranch> branches = stackalloc CaveBranch[maximumBranches];
            for (int sourceX = coordinates.X - 2; sourceX <= coordinates.X + 2; sourceX++) {
                for (int sourceZ = coordinates.Y - 2; sourceZ <= coordinates.Y + 2; sourceZ++) {
                    Random random = new(m_seed + sourceX + 9973 * sourceZ);
                    int originX = sourceX * TerrainColumn.Size;
                    int originZ = sourceZ * TerrainColumn.Size;
                    int startX = originX + random.Int(0, TerrainColumn.SizeMinusOne);
                    int startZ = originZ + random.Int(0, TerrainColumn.SizeMinusOne);
                    if (!random.Bool(0.5f)) {
                        continue;
                    }
                    int startY = (int)CalculateHeight(startX, startZ);
                    int eastY = (int)CalculateHeight(startX + 3, startZ);
                    int southY = (int)CalculateHeight(startX, startZ + 3);
                    Vector3 east = new(3f, eastY - startY, 0f);
                    Vector3 south = new(0f, southY - startY, 3f);
                    Vector3 direction = Vector3.Normalize(Vector3.Cross(east, south));
                    if (!(direction.Y > -0.6f)) {
                        continue;
                    }
                    branches[0] = new CaveBranch(new Vector3(startX, startY - 1, startZ), direction, 0, random.Int(80, 240));
                    int centerX = originX + TerrainColumn.Size / 2;
                    int centerZ = originZ + TerrainColumn.Size / 2;
                    int branchCount = 1;
                    int branchIndex = 0;
                    while (branchIndex < branchCount) {
                        ref CaveBranch branch = ref branches[branchIndex];
                        List<TerrainBrush> brushes = m_brushes.CaveBrushesByType[branch.BrushType];
                        target.PlaceAvoidingWater(
                            brushes[random.Int(0, brushes.Count - 1)],
                            Terrain.ToCell(branch.Position.X),
                            Terrain.ToCell(branch.Position.Y),
                            Terrain.ToCell(branch.Position.Z),
                            waterContents,
                            ref boundary
                        );
                        branch.Position += 2f * branch.Direction;
                        branch.StepsTaken += 2;
                        float offsetX = branch.Position.X - centerX;
                        float offsetZ = branch.Position.Z - centerZ;
                        if (random.Bool(0.5f)) {
                            Vector3 turn = Vector3.Normalize(random.Vector3(1f));
                            if ((offsetX < -25.5f && turn.X < 0f)
                                || (offsetX > 25.5f && turn.X > 0f)) {
                                turn.X = 0f - turn.X;
                            }
                            if ((offsetZ < -25.5f && turn.Z < 0f)
                                || (offsetZ > 25.5f && turn.Z > 0f)) {
                                turn.Z = 0f - turn.Z;
                            }
                            if ((branch.Direction.Y < -0.5f && turn.Y < -10f)
                                || (branch.Direction.Y > 0.1f && turn.Y > 0f)) {
                                turn.Y = 0f - turn.Y;
                            }
                            branch.Direction = Vector3.Normalize(branch.Direction + 0.5f * turn);
                        }
                        if (branch.StepsTaken > 20
                            && random.Bool(0.06f)) {
                            branch.Direction = Vector3.Normalize(random.Vector3(1f) * new Vector3(1f, 0.33f, 1f));
                        }
                        if (branch.StepsTaken > 20
                            && random.Bool(0.05f)) {
                            branch.Direction.Y = 0f;
                            branch.BrushType = MathUtils.Min(branch.BrushType + 2, m_brushes.CaveBrushesByType.Count - 1);
                        }
                        if (branch.StepsTaken > 30
                            && random.Bool(0.03f)) {
                            branch.Direction = new Vector3(0f, -1f, 0f);
                        }
                        if (branch.StepsTaken > 30
                            && branch.Position.Y < 30f
                            && random.Bool(0.02f)) {
                            branch.Direction = new Vector3(0f, 1f, 0f);
                        }
                        if (random.Bool(0.33f)) {
                            branch.BrushType = (int)(MathF.Pow(random.Float(0f, 0.999f), 7f) * m_brushes.CaveBrushesByType.Count);
                        }
                        if (random.Bool(0.06f)
                            && branchCount < maximumBranches
                            && branch.StepsTaken > 20
                            && branch.Position.Y < 58f) {
                            branches[branchCount++] = new CaveBranch(
                                branch.Position,
                                Vector3.Normalize(random.Vector3(1f, 1f) * new Vector3(1f, 0.33f, 1f)),
                                (int)(MathF.Pow(random.Float(0f, 0.999f), 7f) * m_brushes.CaveBrushesByType.Count),
                                random.Int(40, 180)
                            );
                        }
                        if (branch.StepsTaken >= branch.Length
                            || MathF.Abs(offsetX) > 34f
                            || MathF.Abs(offsetZ) > 34f
                            || branch.Position.Y < 5f
                            || branch.Position.Y > 246f) {
                            branchIndex++;
                        }
                        else if (branch.StepsTaken % 20 == 0
                            && branch.Position.Y > CalculateHeight(branch.Position.X, branch.Position.Z) + 1f) {
                            branchIndex++;
                        }
                    }
                }
            }
        }

        const int FeatureBrushOriginY = TerrainColumn.Height / 2;

        static void CreateBrushes(BuiltInBlocks.Indices blockIds) {
            Random random = new(24);
            for (int i = 0; i < 16; i++) {
                TerrainBrush terrainBrush = new();
                int num = random.Int(4, 12);
                for (int j = 0; j < num; j++) {
                    Vector3 vector = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num2 = random.Int(3, 8);
                    Vector3 zero = Vector3.Zero;
                    for (int k = 0; k < num2; k++) {
                        terrainBrush.AddBox(
                            (int)MathF.Floor(zero.X),
                            (int)MathF.Floor(zero.Y),
                            (int)MathF.Floor(zero.Z),
                            1,
                            1,
                            1,
                            blockIds.CoalOre
                        );
                        zero += vector;
                    }
                }
                if (i == 0) {
                    terrainBrush.AddCell(0, 0, 0, blockIds.Coal);
                }
                terrainBrush.Compile();
                m_coalBrushes.Add(terrainBrush);
            }
            for (int l = 0; l < 16; l++) {
                TerrainBrush terrainBrush2 = new();
                int num3 = random.Int(3, 7);
                for (int m = 0; m < num3; m++) {
                    Vector3 vector2 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num4 = random.Int(3, 6);
                    Vector3 zero2 = Vector3.Zero;
                    for (int n = 0; n < num4; n++) {
                        terrainBrush2.AddBox(
                            (int)MathF.Floor(zero2.X),
                            (int)MathF.Floor(zero2.Y),
                            (int)MathF.Floor(zero2.Z),
                            1,
                            1,
                            1,
                            blockIds.IronOre
                        );
                        zero2 += vector2;
                    }
                }
                terrainBrush2.Compile();
                m_ironBrushes.Add(terrainBrush2);
            }
            for (int num5 = 0; num5 < 16; num5++) {
                TerrainBrush terrainBrush3 = new();
                int num6 = random.Int(4, 10);
                for (int num7 = 0; num7 < num6; num7++) {
                    Vector3 vector3 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-2f, 2f), random.Float(-1f, 1f)));
                    int num8 = random.Int(3, 6);
                    Vector3 zero3 = Vector3.Zero;
                    for (int num9 = 0; num9 < num8; num9++) {
                        terrainBrush3.AddBox(
                            (int)MathF.Floor(zero3.X),
                            (int)MathF.Floor(zero3.Y),
                            (int)MathF.Floor(zero3.Z),
                            1,
                            1,
                            1,
                            blockIds.CopperOre
                        );
                        zero3 += vector3;
                    }
                }
                terrainBrush3.Compile();
                m_copperBrushes.Add(terrainBrush3);
            }
            for (int num10 = 0; num10 < 16; num10++) {
                TerrainBrush terrainBrush4 = new();
                int num11 = random.Int(8, 16);
                for (int num12 = 0; num12 < num11; num12++) {
                    Vector3 vector4 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.25f, 0.25f), random.Float(-1f, 1f)));
                    int num13 = random.Int(4, 8);
                    Vector3 zero4 = Vector3.Zero;
                    for (int num14 = 0; num14 < num13; num14++) {
                        terrainBrush4.AddBox(
                            (int)MathF.Floor(zero4.X),
                            (int)MathF.Floor(zero4.Y),
                            (int)MathF.Floor(zero4.Z),
                            1,
                            1,
                            1,
                            blockIds.SaltpeterOre
                        );
                        zero4 += vector4;
                    }
                }
                terrainBrush4.Compile();
                m_saltpeterBrushes.Add(terrainBrush4);
            }
            for (int num15 = 0; num15 < 16; num15++) {
                TerrainBrush terrainBrush5 = new();
                int num16 = random.Int(4, 10);
                for (int num17 = 0; num17 < num16; num17++) {
                    Vector3 vector5 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num18 = random.Int(3, 6);
                    Vector3 zero5 = Vector3.Zero;
                    for (int num19 = 0; num19 < num18; num19++) {
                        terrainBrush5.AddBox(
                            (int)MathF.Floor(zero5.X),
                            (int)MathF.Floor(zero5.Y),
                            (int)MathF.Floor(zero5.Z),
                            1,
                            1,
                            1,
                            blockIds.SulphurOre
                        );
                        zero5 += vector5;
                    }
                }
                terrainBrush5.Compile();
                m_sulphurBrushes.Add(terrainBrush5);
            }
            for (int num20 = 0; num20 < 16; num20++) {
                TerrainBrush terrainBrush6 = new();
                int num21 = random.Int(2, 6);
                for (int num22 = 0; num22 < num21; num22++) {
                    Vector3 vector6 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num23 = random.Int(3, 6);
                    Vector3 zero6 = Vector3.Zero;
                    for (int num24 = 0; num24 < num23; num24++) {
                        terrainBrush6.AddBox(
                            (int)MathF.Floor(zero6.X),
                            (int)MathF.Floor(zero6.Y),
                            (int)MathF.Floor(zero6.Z),
                            1,
                            1,
                            1,
                            blockIds.DiamondOre
                        );
                        zero6 += vector6;
                    }
                }
                terrainBrush6.Compile();
                m_diamondBrushes.Add(terrainBrush6);
            }
            for (int num25 = 0; num25 < 16; num25++) {
                TerrainBrush terrainBrush7 = new();
                int num26 = random.Int(4, 10);
                for (int num27 = 0; num27 < num26; num27++) {
                    Vector3 vector7 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num28 = random.Int(3, 6);
                    Vector3 zero7 = Vector3.Zero;
                    for (int num29 = 0; num29 < num28; num29++) {
                        terrainBrush7.AddBox(
                            (int)MathF.Floor(zero7.X),
                            (int)MathF.Floor(zero7.Y),
                            (int)MathF.Floor(zero7.Z),
                            1,
                            1,
                            1,
                            blockIds.GermaniumOre
                        );
                        zero7 += vector7;
                    }
                }
                terrainBrush7.Compile();
                m_germaniumBrushes.Add(terrainBrush7);
            }
            for (int num30 = 0; num30 < 16; num30++) {
                TerrainBrush terrainBrush8 = new();
                int num31 = random.Int(16, 32);
                for (int num32 = 0; num32 < num31; num32++) {
                    Vector3 vector8 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.75f, 0.75f), random.Float(-1f, 1f)));
                    int num33 = random.Int(6, 12);
                    Vector3 zero8 = Vector3.Zero;
                    for (int num34 = 0; num34 < num33; num34++) {
                        terrainBrush8.AddBox(
                            (int)MathF.Floor(zero8.X),
                            (int)MathF.Floor(zero8.Y),
                            (int)MathF.Floor(zero8.Z),
                            1,
                            1,
                            1,
                            blockIds.Dirt
                        );
                        zero8 += vector8;
                    }
                }
                terrainBrush8.Compile();
                m_dirtPocketBrushes.Add(terrainBrush8);
            }
            for (int num35 = 0; num35 < 16; num35++) {
                TerrainBrush terrainBrush9 = new();
                int num36 = random.Int(16, 32);
                for (int num37 = 0; num37 < num36; num37++) {
                    Vector3 vector9 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.75f, 0.75f), random.Float(-1f, 1f)));
                    int num38 = random.Int(6, 12);
                    Vector3 zero9 = Vector3.Zero;
                    for (int num39 = 0; num39 < num38; num39++) {
                        terrainBrush9.AddBox(
                            (int)MathF.Floor(zero9.X),
                            (int)MathF.Floor(zero9.Y),
                            (int)MathF.Floor(zero9.Z),
                            1,
                            1,
                            1,
                            blockIds.Gravel
                        );
                        zero9 += vector9;
                    }
                }
                terrainBrush9.Compile();
                m_gravelPocketBrushes.Add(terrainBrush9);
            }
            for (int num40 = 0; num40 < 16; num40++) {
                TerrainBrush terrainBrush10 = new();
                int num41 = random.Int(16, 32);
                for (int num42 = 0; num42 < num41; num42++) {
                    Vector3 vector10 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.75f, 0.75f), random.Float(-1f, 1f)));
                    int num43 = random.Int(6, 12);
                    Vector3 zero10 = Vector3.Zero;
                    for (int num44 = 0; num44 < num43; num44++) {
                        terrainBrush10.AddBox(
                            (int)MathF.Floor(zero10.X),
                            (int)MathF.Floor(zero10.Y),
                            (int)MathF.Floor(zero10.Z),
                            1,
                            1,
                            1,
                            blockIds.Limestone
                        );
                        zero10 += vector10;
                    }
                }
                terrainBrush10.Compile();
                m_limestonePocketBrushes.Add(terrainBrush10);
            }
            for (int num45 = 0; num45 < 16; num45++) {
                TerrainBrush terrainBrush11 = new();
                int num46 = random.Int(16, 32);
                for (int num47 = 0; num47 < num46; num47++) {
                    Vector3 vector11 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.1f, 0.1f), random.Float(-1f, 1f)));
                    int num48 = random.Int(6, 12);
                    Vector3 zero11 = Vector3.Zero;
                    for (int num49 = 0; num49 < num48; num49++) {
                        terrainBrush11.AddBox(
                            (int)MathF.Floor(zero11.X),
                            (int)MathF.Floor(zero11.Y),
                            (int)MathF.Floor(zero11.Z),
                            1,
                            1,
                            1,
                            blockIds.Clay
                        );
                        zero11 += vector11;
                    }
                }
                terrainBrush11.Compile();
                m_clayPocketBrushes.Add(terrainBrush11);
            }
            for (int num50 = 0; num50 < 16; num50++) {
                TerrainBrush terrainBrush12 = new();
                int num51 = random.Int(16, 32);
                for (int num52 = 0; num52 < num51; num52++) {
                    Vector3 vector12 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.75f, 0.75f), random.Float(-1f, 1f)));
                    int num53 = random.Int(6, 12);
                    Vector3 zero12 = Vector3.Zero;
                    for (int num54 = 0; num54 < num53; num54++) {
                        terrainBrush12.AddBox(
                            (int)MathF.Floor(zero12.X),
                            (int)MathF.Floor(zero12.Y),
                            (int)MathF.Floor(zero12.Z),
                            1,
                            1,
                            1,
                            blockIds.Sand
                        );
                        zero12 += vector12;
                    }
                }
                terrainBrush12.Compile();
                m_sandPocketBrushes.Add(terrainBrush12);
            }
            for (int num55 = 0; num55 < 16; num55++) {
                TerrainBrush terrainBrush13 = new();
                int num56 = random.Int(16, 32);
                for (int num57 = 0; num57 < num56; num57++) {
                    Vector3 vector13 = 0.5f
                        * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-0.75f, 0.75f), random.Float(-1f, 1f)));
                    int num58 = random.Int(6, 12);
                    Vector3 zero13 = Vector3.Zero;
                    for (int num59 = 0; num59 < num58; num59++) {
                        terrainBrush13.AddBox(
                            (int)MathF.Floor(zero13.X),
                            (int)MathF.Floor(zero13.Y),
                            (int)MathF.Floor(zero13.Z),
                            1,
                            1,
                            1,
                            blockIds.Basalt
                        );
                        zero13 += vector13;
                    }
                }
                terrainBrush13.Compile();
                m_basaltPocketBrushes.Add(terrainBrush13);
            }
            for (int num60 = 0; num60 < 16; num60++) {
                TerrainBrush terrainBrush14 = new();
                int num61 = random.Int(16, 32);
                for (int num62 = 0; num62 < num61; num62++) {
                    Vector3 vector14 = 0.5f * Vector3.Normalize(new Vector3(random.Float(-1f, 1f), random.Float(-1f, 1f), random.Float(-1f, 1f)));
                    int num63 = random.Int(5, 10);
                    Vector3 zero14 = Vector3.Zero;
                    for (int num64 = 0; num64 < num63; num64++) {
                        terrainBrush14.AddBox(
                            (int)MathF.Floor(zero14.X),
                            (int)MathF.Floor(zero14.Y),
                            (int)MathF.Floor(zero14.Z),
                            1,
                            1,
                            1,
                            blockIds.Granite
                        );
                        zero14 += vector14;
                    }
                }
                terrainBrush14.Compile();
                m_granitePocketBrushes.Add(terrainBrush14);
            }
            int[] array = [4, 6, 8];
            for (int num65 = 0; num65 < 4 * array.Length; num65++) {
                TerrainBrush terrainBrush15 = new();
                int num66 = array[num65 / 4];
                int num67 = num65 % 2 + 1;
                float num68 = num65 % 4 == 2 ? 0.5f : 1f;
                int num69 = num65 % 4 == 1 ? num66 * num66 : 2 * num66 * num66;
                for (int num70 = 0; num70 < num69; num70++) {
                    Vector2 vector15 = random.Vector2(0f, num66);
                    float num71 = vector15.Length();
                    int num72 = random.Int(3, 4);
                    int sizeY = 1 + (int)MathUtils.Lerp(MathUtils.Max(num66 / 3, 2.5f) * num68, 0f, num71 / num66) + random.Int(0, 1);
                    terrainBrush15.AddBox(
                        (int)MathF.Floor(vector15.X),
                        0,
                        (int)MathF.Floor(vector15.Y),
                        num72,
                        sizeY,
                        num72,
                        BuiltInBlocks.Air
                    );
                    terrainBrush15.AddBox(
                        (int)MathF.Floor(vector15.X),
                        -num67,
                        (int)MathF.Floor(vector15.Y),
                        num72,
                        num67,
                        num72,
                        blockIds.Water
                    );
                }
                terrainBrush15.Compile();
                m_waterPocketBrushes.Add(terrainBrush15);
            }
            int[] array2 = [8, 12, 14, 16];
            for (int num73 = 0; num73 < 4 * array2.Length; num73++) {
                TerrainBrush terrainBrush16 = new();
                int num74 = array2[num73 / 4];
                int num75 = num74 + 2;
                float num76 = num73 % 4 == 2 ? 0.5f : 1f;
                int num77 = num73 % 4 == 1 ? num74 * num74 : 2 * num74 * num74;
                for (int num78 = 0; num78 < num77; num78++) {
                    Vector2 vector16 = random.Vector2(0f, num74);
                    float num79 = vector16.Length();
                    int num80 = random.Int(3, 4);
                    int sizeY2 = 1 + (int)MathUtils.Lerp(MathUtils.Max(num74 / 3, 2.5f) * num76, 0f, num79 / num74) + random.Int(0, 1);
                    int num81 = 1 + (int)MathUtils.Lerp(num75, 0f, num79 / num74) + random.Int(0, 1);
                    terrainBrush16.AddBox(
                        (int)MathF.Floor(vector16.X),
                        0,
                        (int)MathF.Floor(vector16.Y),
                        num80,
                        sizeY2,
                        num80,
                        BuiltInBlocks.Air
                    );
                    terrainBrush16.AddBox(
                        (int)MathF.Floor(vector16.X),
                        -num81,
                        (int)MathF.Floor(vector16.Y),
                        num80,
                        num81,
                        num80,
                        blockIds.Magma
                    );
                }
                terrainBrush16.Compile();
                m_magmaPocketBrushes.Add(terrainBrush16);
            }
            for (int num82 = 0; num82 < 7; num82++) {
                m_caveBrushesByType.Add([]);
                for (int num83 = 0; num83 < 3; num83++) {
                    TerrainBrush terrainBrush17 = new();
                    int num84 = 6 + 4 * num82;
                    int max = 3 + num82 / 3;
                    int max2 = 9 + num82;
                    for (int num85 = 0; num85 < num84; num85++) {
                        int num86 = random.Int(2, max);
                        int num87 = random.Int(8, max2) - 2 * num86;
                        Vector3 vector17 = 0.5f * new Vector3(random.Float(-1f, 1f), random.Float(0f, 1f), random.Float(-1f, 1f));
                        Vector3 zero15 = Vector3.Zero;
                        for (int num88 = 0; num88 < num87; num88++) {
                            terrainBrush17.AddBox(
                                (int)MathF.Floor(zero15.X) - num86 / 2,
                                (int)MathF.Floor(zero15.Y) - num86 / 2,
                                (int)MathF.Floor(zero15.Z) - num86 / 2,
                                num86,
                                num86,
                                num86,
                                BuiltInBlocks.Air
                            );
                            zero15 += vector17;
                        }
                    }
                    terrainBrush17.Compile();
                    m_caveBrushesByType[num82].Add(terrainBrush17);
                }
            }
            ModsManager.HookAction(
                "OnTerrainBrushesCreated",
                loader => {
                    loader.OnTerrainBrushesCreated();
                    return false;
                }
            );
        }
    }
}
