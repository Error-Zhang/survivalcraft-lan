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
            sectionMask = FindMineralHostSections(chunk, sectionMask);
            if (sectionMask == 0) {
                return;
            }
            Span<(int MinY, int MaxY)> bands = stackalloc (int, int)[TerrainColumn.SlicesCount];
            int bandCount = CollectUndergroundHeightBands(sectionMask, bands);
            EmitMinerals(new UndergroundPlacementTarget(chunk, bands[..bandCount]), chunk.Coords);
        }

        uint FindMineralHostSections(TerrainColumn chunk, uint sectionMask) {
            long granite = BlockIds.Granite;
            long basalt = BlockIds.Basalt;
            long sandstone = BlockIds.Sandstone;
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                uint bit = 1u << sectionY;
                if ((sectionMask & bit) == 0) {
                    continue;
                }
                VoxelValue uniform = default;
                if (chunk.GetStoredVoxelChunk(sectionY) is VoxelChunk section && !section.TryGetUniformValue(out uniform)) {
                    continue;
                }
                // 矿物笔刷只替换匹配的完整体素值。同质区段若没有宿主岩石，本阶段也无法产生宿主岩石。
                long value = (long)uniform.Packed;
                if (value != granite && value != basalt && value != sandstone) {
                    sectionMask &= ~bit;
                }
            }
            return sectionMask;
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
                        target.Place(m_brushes.CoalBrushes[random.Int(0, m_brushes.CoalBrushes.Length - 1)], x2, y2, z, BlockIds.Granite);
                    }
                    int num4 = (int)(6f + 2f * num2 * SimplexNoise.OctavedNoise(i + 1211, j + 396, 0.33f, 1, 1f, 1f));
                    for (int m = 0; m < num4; m++) {
                        int x3 = i * 16 + random.Int(0, 15);
                        int y3 = random.Int(20, 65);
                        int z2 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.CopperBrushes[random.Int(0, m_brushes.CopperBrushes.Length - 1)], x3, y3, z2, BlockIds.Granite);
                    }
                    int num5 = (int)(5f + 2f * num2 * SimplexNoise.OctavedNoise(i + 713, j + 211, 0.33f, 1, 1f, 1f));
                    for (int n = 0; n < num5; n++) {
                        int x4 = i * 16 + random.Int(0, 15);
                        int y4 = random.Int(2, 40);
                        int z3 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.IronBrushes[random.Int(0, m_brushes.IronBrushes.Length - 1)], x4, y4, z3, BlockIds.Basalt);
                    }
                    int num6 = (int)(3f + 3f * num2 * SimplexNoise.OctavedNoise(i + 915, j + 272, 0.33f, 1, 1f, 1f));
                    for (int num7 = 0; num7 < num6; num7++) {
                        int x5 = i * 16 + random.Int(0, 15);
                        int y5 = random.Int(50, 90);
                        int z4 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SaltpeterBrushes[random.Int(0, m_brushes.SaltpeterBrushes.Length - 1)], x5, y5, z4, BlockIds.Sandstone);
                    }
                    int num8 = (int)(3f + 2f * num2 * SimplexNoise.OctavedNoise(i + 711, j + 1194, 0.33f, 1, 1f, 1f));
                    for (int num9 = 0; num9 < num8; num9++) {
                        int x6 = i * 16 + random.Int(0, 15);
                        int y6 = random.Int(2, 40);
                        int z5 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SulphurBrushes[random.Int(0, m_brushes.SulphurBrushes.Length - 1)], x6, y6, z5, BlockIds.Basalt);
                    }
                    int num10 = (int)(0.5f + 2f * num2 * SimplexNoise.OctavedNoise(i + 432, j + 907, 0.33f, 1, 1f, 1f));
                    for (int num11 = 0; num11 < num10; num11++) {
                        int x7 = i * 16 + random.Int(0, 15);
                        int y7 = random.Int(2, 15);
                        int z6 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.DiamondBrushes[random.Int(0, m_brushes.DiamondBrushes.Length - 1)], x7, y7, z6, BlockIds.Basalt);
                    }
                    int num12 = (int)(3f + 2f * num2 * SimplexNoise.OctavedNoise(i + 799, j + 131, 0.33f, 1, 1f, 1f));
                    for (int num13 = 0; num13 < num12; num13++) {
                        int x8 = i * 16 + random.Int(0, 15);
                        int y8 = random.Int(2, 50);
                        int z7 = j * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GermaniumBrushes[random.Int(0, m_brushes.GermaniumBrushes.Length - 1)], x8, y8, z7, BlockIds.Basalt);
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
                        target.Place(m_brushes.DirtPocketBrushes[random.Int(0, m_brushes.DirtPocketBrushes.Length - 1)], x, y, z, BlockIds.Granite);
                    }
                    for (int m = 0; m < 20; m++) {
                        int x2 = num * 16 + random.Int(0, 15);
                        int y2 = random.Int(20, 120);
                        int z2 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GravelPocketBrushes[random.Int(0, m_brushes.GravelPocketBrushes.Length - 1)], x2, y2, z2, BlockIds.Granite);
                    }
                    for (int n = 0; n < 5; n++) {
                        int x3 = num * 16 + random.Int(0, 15);
                        int y3 = random.Int(10, 200);
                        int z3 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.LimestonePocketBrushes[random.Int(0, m_brushes.LimestonePocketBrushes.Length - 1)], x3, y3, z3, BlockIds.Granite);
                    }
                    for (int num5 = 0; num5 < 1; num5++) {
                        int x4 = num * 16 + random.Int(0, 15);
                        int y4 = random.Int(50, 70);
                        int z4 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.ClayPocketBrushes[random.Int(0, m_brushes.ClayPocketBrushes.Length - 1)], x4, y4, z4, BlockIds.Granite);
                    }
                    for (int num6 = 0; num6 < 20; num6++) {
                        int x5 = num * 16 + random.Int(0, 15);
                        int y5 = random.Int(20, 120);
                        int z5 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.SandPocketBrushes[random.Int(0, m_brushes.SandPocketBrushes.Length - 1)], x5, y5, z5, BlockIds.Sandstone);
                    }
                    for (int num7 = 0; num7 < 4; num7++) {
                        int x6 = num * 16 + random.Int(0, 15);
                        int y6 = random.Int(40, 60);
                        int z6 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.BasaltPocketBrushes[random.Int(0, m_brushes.BasaltPocketBrushes.Length - 1)], x6, y6, z6, BlockIds.Sandstone);
                    }
                    for (int num8 = 0; num8 < 3; num8++) {
                        int x7 = num * 16 + random.Int(0, 15);
                        int y7 = random.Int(20, 40);
                        int z7 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.BasaltPocketBrushes[random.Int(0, m_brushes.BasaltPocketBrushes.Length - 1)], x7, y7, z7, BlockIds.Granite);
                    }
                    for (int num9 = 0; num9 < 6; num9++) {
                        int x8 = num * 16 + random.Int(0, 15);
                        int y8 = random.Int(4, 50);
                        int z8 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GranitePocketBrushes[random.Int(0, m_brushes.GranitePocketBrushes.Length - 1)], x8, y8, z8, BlockIds.Basalt);
                    }
                    for (int num10 = 0; num10 < 20; num10++) {
                        int x9 = num * 16 + random.Int(0, 15);
                        int y9 = random.Int(4, 120);
                        int z9 = num2 * 16 + random.Int(0, 15);
                        target.Place(m_brushes.GravelPocketBrushes[random.Int(0, m_brushes.GravelPocketBrushes.Length - 1)], x9, y9, z9, BlockIds.Basalt);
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
                            target.Place(m_brushes.WaterPocketBrushes[random.Int(0, m_brushes.WaterPocketBrushes.Length - 1)],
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
                            target.Place(m_brushes.MagmaPocketBrushes[random.Int(0, m_brushes.MagmaPocketBrushes.Length - 1)],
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
            // 内置洞穴刷子写入空气。水体编号缺失时，部分分段无法沿用避水规则。
            if (sectionMask != AllBaseSections && waterContents == BuiltInBlocks.Air) {
                return false;
            }
            // 洞穴只写入默认空气。未分配的分段已经是默认空气，含光照或数据的空气仍需雕刻。
            for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
                uint bit = 1u << section;
                if ((sectionMask & bit) != 0 && chunk.GetStoredVoxelChunk(section) == null) {
                    sectionMask &= ~bit;
                }
            }
            if (sectionMask == 0) {
                return true;
            }
            Span<(int MinY, int MaxY)> bands = stackalloc (int, int)[TerrainColumn.SlicesCount];
            int bandCount = CollectUndergroundHeightBands(sectionMask, bands);
            Span<ulong> waterFaces = stackalloc ulong[CaveWaterBoundary.FaceCount * CaveWaterBoundary.WordsPerFace];
            CaveWaterBoundary boundary = new(waterFaces, m_sampleCaveWaterFace, OceanLevel);
            EmitCaves(new UndergroundPlacementTarget(chunk, bands[..bandCount]), chunk.Coords, waterContents, ref boundary);
            return true;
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
                        ReadOnlySpan<TerrainBrush> brushes = m_brushes.GetCaveBrushes(branch.BrushType);
                        target.PlaceAvoidingWater(
                            brushes[random.Int(0, brushes.Length - 1)],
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
                            branch.BrushType = MathUtils.Min(branch.BrushType + 2, m_brushes.CaveTypeCount - 1);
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
                            branch.BrushType = (int)(MathF.Pow(random.Float(0f, 0.999f), 7f) * m_brushes.CaveTypeCount);
                        }
                        if (random.Bool(0.06f)
                            && branchCount < maximumBranches
                            && branch.StepsTaken > 20
                            && branch.Position.Y < 58f) {
                            branches[branchCount++] = new CaveBranch(
                                branch.Position,
                                Vector3.Normalize(random.Vector3(1f, 1f) * new Vector3(1f, 0.33f, 1f)),
                                (int)(MathF.Pow(random.Float(0f, 0.999f), 7f) * m_brushes.CaveTypeCount),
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
    }
}
