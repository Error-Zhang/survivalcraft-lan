using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateTraps(TerrainColumn chunk) => GenerateTraps(chunk, AllBaseSections);

        internal void GenerateTraps(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            _ = m_subsystemTerrain.Terrain;
            Random random = new(m_seed + chunk.Coords.X + 2113 * chunk.Coords.Y);
            if (!random.Bool(0.15f)
                || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 50f)) {
                return;
            }

            bool wholeColumn = sectionMask == AllBaseSections;
            // 最多两次选址。按区段生成时，第二次也能读到第一次在未选区段的改动。
            TrapPlacement? previousTrap = null;
            int attempts = random.Int(0, 2);
            for (int attempt = 0; attempt < attempts; attempt++) {
                int width = random.Int(2, 5);
                int length = random.Int(2, 5);
                int x = random.Int(1, TerrainColumn.Size - width - 2);
                int z = random.Int(1, TerrainColumn.Size - length - 2);
                bool withSpikes = random.Float(0f, 1f) < 0.5f;
                int depth = random.Int(3, 5);
                int surfaceY = FindTrapSurface(chunk, previousTrap, x, z, x + width, z + length);
                if (surfaceY - depth < 5) {
                    continue;
                }

                TrapPlacement trap = new(x, z, x + width, z + length, surfaceY, surfaceY - depth + 1, withSpikes);
                ApplyTrap(chunk, sectionMask, wholeColumn, random, trap);
                if (!wholeColumn) {
                    previousTrap = trap;
                }
            }
        }

        readonly record struct TrapPlacement(int X, int Z, int EndX, int EndZ, int SurfaceY, int BottomY, bool WithSpikes) {
            public bool Covers(int x, int z) => x >= X && x < EndX && z >= Z && z < EndZ;
        }

        int FindTrapSurface(TerrainColumn chunk, TrapPlacement? previousTrap, int startX, int startZ, int endX, int endZ) {
            int surfaceY = -1;
            int grass = BlockIds.Grass;
            for (int x = startX - 1; x <= endX; x++) {
                for (int z = startZ - 1; z <= endZ; z++) {
                    TrapPlacement? overlay = previousTrap is TrapPlacement trap && trap.Covers(x, z) ? trap : null;
                    int y = chunk.CalculateTopmostCellHeight(x, z);
                    if (overlay is TrapPlacement overlayTrap) {
                        y = Math.Max(y, overlayTrap.SurfaceY);
                        while (y > 0 && GetTrapCellContents(chunk, overlay, x, y, z) == BuiltInBlocks.Air) {
                            y--;
                        }
                    }
                    int lowerLimit = Math.Max(y - 20, 5);
                    while (y >= lowerLimit && GetTrapCellContents(chunk, overlay, x, y, z) != grass) {
                        y--;
                    }
                    if ((surfaceY >= 0 && surfaceY != y) || GetTrapCellContents(chunk, overlay, x, y, z) != grass) {
                        return -1;
                    }
                    surfaceY = y;
                }
            }
            return surfaceY;
        }

        int GetTrapCellContents(TerrainColumn chunk, TrapPlacement? overlay, int x, int y, int z) {
            if (overlay is not TrapPlacement trap || y < trap.BottomY || y > trap.SurfaceY) {
                return chunk.GetCellContentsFast(x, y, z);
            }
            if (y == trap.SurfaceY) {
                return BlockIds.GrassTrap;
            }
            return y == trap.BottomY && trap.WithSpikes ? BlockIds.SpikedPlank : BuiltInBlocks.Air;
        }

        void ApplyTrap(TerrainColumn chunk, uint sectionMask, bool wholeColumn, Random random, TrapPlacement trap) {
            long cover = Terrain.MakeBlockValue(BlockIds.GrassTrap);
            bool writeCover = Writes(trap.SurfaceY);
            bool writeSpikes = Writes(trap.BottomY);
            for (int x = trap.X; x < trap.EndX; x++) {
                for (int z = trap.Z; z < trap.EndZ; z++) {
                    for (int y = trap.SurfaceY - 1; y >= trap.BottomY; y--) {
                        if (Writes(y)) {
                            chunk.SetCellValueFast(x, y, z, BuiltInBlocks.Air);
                        }
                    }
                    if (writeCover) {
                        chunk.SetCellValueFast(x, trap.SurfaceY, z, cover);
                    }
                    if (trap.WithSpikes) {
                        int data = SpikedPlankBlock.SetSpikesState(0, random.Float(0f, 1f) < 0.33f);
                        if (writeSpikes) {
                            chunk.SetCellValueFast(x, trap.BottomY, z, Terrain.MakeBlockValue(BlockIds.SpikedPlank, 0, data));
                        }
                    }
                }
            }

            bool Writes(int y) => wholeColumn || (sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0;
        }

        public virtual void GenerateGraves(TerrainColumn chunk) => GenerateGraves(chunk, AllBaseSections);

        internal void GenerateGraves(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (!TGExtras || sectionMask == 0) {
                return;
            }
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new((int)MathUtils.Hash((uint)(m_seed + x + 10323 * y)));
            if (!(random.Float(0f, 1f) < 0.033f)
                || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 10f)) {
                return;
            }
            GraveColumn column = new(chunk, sectionMask);
            int num = random.Int(0, MathUtils.Max(1, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(6, 9);
                int num3 = random.Int(6, 9);
                int num4 = random.Bool(0.2f) ? random.Int(6, 20) : random.Int(1, 5);
                bool flag = random.Bool(0.5f);
                for (int j = 0; j < num4; j++) {
                    int num5 = num2 + random.Int(-4, 4);
                    int num6 = num3 + random.Int(-4, 4);
                    int num7 = column.GetTopmostHeight(num5, num6);
                    if (num7 < 10
                        || num7 > 246) {
                        continue;
                    }
                    int num8 = random.Int(0, 3);
                    for (int k = 0; k < 4; k++) {
                        int num9 = (k + num8) % 4;
                        Point3 p = CellFace.FaceToPoint3(num9);
                        Point3 p2 = new(-p.Z, p.Y, p.X);
                        int num10 = p.X < 0 ? num5 - 2 : num5 - 1;
                        int num11 = p.X > 0 ? num5 + 2 : num5 + 1;
                        int num12 = p.Z < 0 ? num6 - 2 : num6 - 1;
                        int num13 = p.Z > 0 ? num6 + 2 : num6 + 1;
                        for (int l = num10; l <= num11; l++) {
                            for (int m = num7 - 2; m <= num7 + 2; m++) {
                                for (int n = num12; n <= num13; n++) {
                                    int num14 = column.GetContents(l, m, n);
                                    Block block = m_registry.Blocks[num14];
                                    if (m > num7) {
                                        if (!block.Properties.Physics.IsCollidable) {
                                            continue;
                                        }
                                    }
                                    else if (num14 == BlockIds.Grass
                                        || num14 == BlockIds.Dirt
                                        || num14 == BlockIds.Sand
                                        || num14 == BlockIds.Granite
                                        || num14 == BlockIds.Sandstone) {
                                        continue;
                                    }
                                    goto IL_06ac;
                                }
                            }
                        }
                        int num15 = random.Int(0, 7);
                        int data = GravestoneBlock.SetVariant(GravestoneBlock.SetRotation(0, num9 % 2), num15);
                        long? num16 = null;
                        int contents = BlockIds.StoneStairs;
                        int contents2 = BlockIds.StoneSlab;
                        if (num15 >= 4
                            && !flag) {
                            int cellContentsFast = column.GetContents(num5, num7, num6);
                            if (cellContentsFast == BlockIds.Sand
                                || cellContentsFast == BlockIds.Sandstone) {
                                num16 = Terrain.MakeBlockValue(BlockIds.Sandstone);
                                contents = BlockIds.SandstoneStairs;
                                contents2 = BlockIds.SandstoneSlab;
                            }
                            else if (random.Float(0f, 1f) < 0.5f) {
                                num16 = Terrain.MakeBlockValue(BlockIds.Granite);
                                contents = BlockIds.StoneStairs;
                                contents2 = BlockIds.StoneSlab;
                            }
                            else {
                                num16 = Terrain.MakeBlockValue(BlockIds.Basalt);
                                contents = BlockIds.BasaltStairs;
                                contents2 = BlockIds.BasaltSlab;
                            }
                        }
                        bool flag2 = num16.HasValue && random.Bool(0.33f);
                        float num17 = random.Float(0f, 1f);
                        float num18 = random.Float(0f, 1f);
                        int num19 = random.Int(-1, 0);
                        int num20 = random.Int(1, 2);
                        int num21 = flag2 ? num7 + 2 : num7 + 1;
                        column.TrackOmittedWrites = j + 1 < num4;
                        column.SetCell(num5, num21, num6, Terrain.MakeBlockValue(BlockIds.Gravestone, 0, data));
                        for (int num22 = num19; num22 <= num20; num22++) {
                            int num23 = num5 + p.X * num22;
                            int num24 = num6 + p.Z * num22;
                            if (num22 == 0
                                || num22 == 1) {
                                column.SetCell(num23, num21 - 2, num24, Terrain.MakeBlockValue(BlockIds.TreasureGenerator));
                                if (num16.HasValue) {
                                    column.SetCell(num23, num21 - 1, num24, num16.Value);
                                    if (num22 == 1) {
                                        long num25 = BuiltInBlocks.Air;
                                        if (num18 < 0.2f) {
                                            num25 = Terrain.MakeBlockValue(BlockIds.RedFlower);
                                        }
                                        else if (num18 < 0.3f) {
                                            num25 = Terrain.MakeBlockValue(BlockIds.PurpleFlower);
                                        }
                                        else if (num18 < 0.4f) {
                                            num25 = Terrain.MakeBlockValue(BlockIds.WhiteFlower);
                                        }
                                        else if (num18 < 0.5f) {
                                            num25 = Terrain.MakeBlockValue(BlockIds.Torch, 0, 4);
                                        }
                                        else if (num18 < 0.6f) {
                                            num25 = Terrain.MakeBlockValue(BlockIds.JackOLantern, 0, CellFace.OppositeFace(num9));
                                        }
                                        if (num25 != BuiltInBlocks.Air) {
                                            column.SetCell(num23, num21, num24, num25);
                                        }
                                    }
                                }
                            }
                            if (!flag2) {
                                continue;
                            }
                            if (num17 < 0.3f) {
                                long value = Terrain.MakeBlockValue(contents, 0, StairsBlock.SetRotation(0, CellFace.Point3ToFace(p2)));
                                long value2 = Terrain.MakeBlockValue(
                                    contents,
                                    0,
                                    StairsBlock.SetRotation(0, CellFace.OppositeFace(CellFace.Point3ToFace(p2)))
                                );
                                column.SetCell(num23 + p2.X, num21 - 1, num24 + p2.Z, value);
                                column.SetCell(num23 - p2.X, num21 - 1, num24 - p2.Z, value2);
                                if (num22 == -1) {
                                    long value3 = Terrain.MakeBlockValue(
                                        contents,
                                        0,
                                        StairsBlock.SetRotation(0, CellFace.OppositeFace(CellFace.Point3ToFace(p)))
                                    );
                                    column.SetCell(num23, num21 - 1, num24, value3);
                                }
                                if (num22 == 2) {
                                    long value4 = Terrain.MakeBlockValue(contents, 0, StairsBlock.SetRotation(0, CellFace.Point3ToFace(p)));
                                    column.SetCell(num23, num21 - 1, num24, value4);
                                }
                            }
                            else if (num17 < 0.4f) {
                                column.SetCell(num23 + p2.X, num21 - 1, num24 + p2.Z, Terrain.MakeBlockValue(contents2));
                                column.SetCell(num23 - p2.X, num21 - 1, num24 - p2.Z, Terrain.MakeBlockValue(contents2));
                                if (num22 == -1) {
                                    column.SetCell(num23, num21 - 1, num24, Terrain.MakeBlockValue(contents2));
                                }
                                if (num22 == 2) {
                                    column.SetCell(num23, num21 - 1, num24, Terrain.MakeBlockValue(contents2));
                                }
                            }
                            else if (num17 < 0.6f) {
                                if (num22 == 0
                                    || num22 == 1) {
                                    column.SetCell(
                                        num23 + p2.X,
                                        num21 - 1,
                                        num24 + p2.Z,
                                        Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.Point3ToFace(p2))
                                    );
                                    column.SetCell(
                                        num23 - p2.X,
                                        num21 - 1,
                                        num24 - p2.Z,
                                        Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.OppositeFace(CellFace.Point3ToFace(p2)))
                                    );
                                }
                                if (num22 == -1) {
                                    column.SetCell(num23, num21 - 1, num24, Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.OppositeFace(num9)));
                                }
                                if (num22 == 2) {
                                    column.SetCell(num23, num21 - 1, num24, Terrain.MakeBlockValue(BlockIds.Torch, 0, num9));
                                }
                            }
                        }
                        break;
                    IL_06ac:;
                    }
                }
            }
        }

        struct GraveColumn {
            readonly TerrainColumn m_chunk;
            readonly uint m_sectionMask;
            readonly bool m_wholeColumn;
            Dictionary<int, int> m_omittedContents;
            short[] m_omittedTop;

            public GraveColumn(TerrainColumn chunk, uint sectionMask) {
                m_chunk = chunk;
                m_sectionMask = sectionMask;
                m_wholeColumn = sectionMask == AllBaseSections;
            }

            public bool TrackOmittedWrites { get; set; }

            public readonly int GetContents(int x, int y, int z) {
                if (m_omittedContents != null && m_omittedContents.TryGetValue(TerrainColumn.CalculateCellIndex(x, y, z), out int contents)) {
                    return contents;
                }
                return m_chunk.GetCellContentsFast(x, y, z);
            }

            public readonly int GetTopmostHeight(int x, int z) {
                int y = m_chunk.CalculateTopmostCellHeight(x, z);
                int omittedTop = m_omittedTop?[x + z * TerrainColumn.Size] ?? 0;
                if (omittedTop > 0) {
                    y = Math.Max(y, omittedTop);
                    while (y > 0 && GetContents(x, y, z) == BuiltInBlocks.Air) {
                        y--;
                    }
                }
                return y;
            }

            public void SetCell(int x, int y, int z, long value) {
                if (m_wholeColumn || (m_sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                    m_chunk.SetCellValueFast(x, y, z, value);
                }
                else if (TrackOmittedWrites) {
                    // 选址只读取方块编号。记录未实际写入的墓穴方块，参与下一次选址。
                    m_omittedContents ??= new();
                    m_omittedContents[TerrainColumn.CalculateCellIndex(x, y, z)] = Terrain.ExtractContents(value);
                    m_omittedTop ??= new short[TerrainColumn.Size * TerrainColumn.Size];
                    int shaft = x + z * TerrainColumn.Size;
                    m_omittedTop[shaft] = (short)Math.Max(m_omittedTop[shaft], y);
                }
            }
        }

        public virtual void GenerateCairns(TerrainColumn chunk) => GenerateCairns(chunk, AllBaseSections);

        internal void GenerateCairns(TerrainColumn chunk, uint sectionMask) {
            sectionMask &= AllBaseSections;
            if (sectionMask == 0) {
                return;
            }

            const int minimumY = 190;
            int candidateY = minimumY;
            Point2 candidate = default;
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    if (chunk.GetCellContentsFast(x, candidateY, z) == BuiltInBlocks.Air) {
                        continue;
                    }
                    for (int y = candidateY + 1; y < TerrainColumn.Height; y++) {
                        if (chunk.GetCellContentsFast(x, y, z) == BuiltInBlocks.Air) {
                            candidateY = y;
                            candidate = new Point2(x, z);
                            break;
                        }
                    }
                }
            }
            // 边缘竖列同样参与高度比较。只在最终候选处检查边界和区段掩码。
            if (candidate.X > 0 && candidate.X < TerrainColumn.SizeMinusOne
                && candidate.Y > 0 && candidate.Y < TerrainColumn.SizeMinusOne
                && (sectionMask & (1u << (candidateY >> VoxelChunk.SizeBits))) != 0) {
                int data = Math.Clamp((int)(4f * MathUtils.LinearStep(minimumY, TerrainColumn.Height, candidateY)), 0, 3);
                chunk.SetCellValueFast(candidate.X, candidateY, candidate.Y, Terrain.MakeBlockValue(BlockIds.Cairn, 0, data));
            }
        }
    }
}
