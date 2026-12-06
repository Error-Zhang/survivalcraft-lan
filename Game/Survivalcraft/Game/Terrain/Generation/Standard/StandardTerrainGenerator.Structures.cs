using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateTraps(TerrainColumn chunk) {
            if (!TGExtras) {
                return;
            }
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            _ = m_subsystemTerrain.Terrain;
            Random random = new(m_seed + x + 2113 * y);
            if (!random.Bool(0.15f)
                || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 50f)) {
                return;
            }
            int num = random.Int(0, MathUtils.Max(2, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(2, 5);
                int num3 = random.Int(2, 5);
                int num4 = random.Int(1, 16 - num2 - 2);
                int num5 = random.Int(1, 16 - num3 - 2);
                bool flag = random.Float(0f, 1f) < 0.5f;
                int num6 = random.Int(3, 5);
                int? num7 = null;
                int num8 = num4 - 1;
                while (true) {
                    if (num8 < num4 + num2 + 1) {
                        for (int j = num5 - 1; j < num5 + num3 + 1; j++) {
                            int num9 = chunk.CalculateTopmostCellHeight(num8, j);
                            int num10 = MathUtils.Max(num9 - 20, 5);
                            while (num9 >= num10
                                && chunk.GetCellContentsFast(num8, num9, j) != BlockIds.Grass) {
                                num9--;
                            }
                            if (num7.HasValue
                                && num7 != num9) {
                                goto end_IL_01a0;
                            }
                            num7 = num9;
                            if (chunk.GetCellContentsFast(num8, num9, j) != BlockIds.Grass) {
                                goto end_IL_01a0;
                            }
                        }
                        num8++;
                        continue;
                    }
                    if (!num7.HasValue
                        || num7 - num6 < 5) {
                        break;
                    }
                    for (int k = num4; k < num4 + num2; k++) {
                        for (int l = num5; l < num5 + num3; l++) {
                            for (int num11 = num7.Value - 1; num11 >= num7 - num6 + 1; num11--) {
                                chunk.SetCellValueFast(k, num11, l, Terrain.MakeBlockValue(BuiltInBlocks.Air));
                            }
                            chunk.SetCellValueFast(k, num7.Value, l, Terrain.MakeBlockValue(BlockIds.GrassTrap));
                            if (flag) {
                                int data = SpikedPlankBlock.SetSpikesState(0, random.Float(0f, 1f) < 0.33f);
                                chunk.SetCellValueFast(k, num7.Value - num6 + 1, l, Terrain.MakeBlockValue(BlockIds.SpikedPlank, 0, data));
                            }
                        }
                    }
                    break;
                end_IL_01a0:
                    break;
                }
            }
        }

        public virtual void GenerateGraves(TerrainColumn chunk) {
            if (!TGExtras) {
                return;
            }
            int x = chunk.Coords.X;
            int y = chunk.Coords.Y;
            Random random = new((int)MathUtils.Hash((uint)(m_seed + x + 10323 * y)));
            if (!(random.Float(0f, 1f) < 0.033f)
                || !(CalculateOceanShoreDistance(chunk.Origin.X, chunk.Origin.Y) > 10f)) {
                return;
            }
            int num = random.Int(0, MathUtils.Max(1, 1));
            for (int i = 0; i < num; i++) {
                int num2 = random.Int(6, 9);
                int num3 = random.Int(6, 9);
                int num4 = random.Bool(0.2f) ? random.Int(6, 20) : random.Int(1, 5);
                bool flag = random.Bool(0.5f);
                for (int j = 0; j < num4; j++) {
                    int num5 = num2 + random.Int(-4, 4);
                    int num6 = num3 + random.Int(-4, 4);
                    int num7 = chunk.CalculateTopmostCellHeight(num5, num6);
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
                                    int num14 = Terrain.ExtractContents(chunk.GetCellValueFast(l, m, n));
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
                            int cellContentsFast = chunk.GetCellContentsFast(num5, num7, num6);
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
                        chunk.SetCellValueFast(num5, num21, num6, Terrain.MakeBlockValue(BlockIds.Gravestone, 0, data));
                        for (int num22 = num19; num22 <= num20; num22++) {
                            int num23 = num5 + p.X * num22;
                            int num24 = num6 + p.Z * num22;
                            if (num22 == 0
                                || num22 == 1) {
                                chunk.SetCellValueFast(num23, num21 - 2, num24, Terrain.MakeBlockValue(BlockIds.TreasureGenerator));
                                if (num16.HasValue) {
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, num16.Value);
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
                                            chunk.SetCellValueFast(num23, num21, num24, num25);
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
                                chunk.SetCellValueFast(num23 + p2.X, num21 - 1, num24 + p2.Z, value);
                                chunk.SetCellValueFast(num23 - p2.X, num21 - 1, num24 - p2.Z, value2);
                                if (num22 == -1) {
                                    long value3 = Terrain.MakeBlockValue(
                                        contents,
                                        0,
                                        StairsBlock.SetRotation(0, CellFace.OppositeFace(CellFace.Point3ToFace(p)))
                                    );
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, value3);
                                }
                                if (num22 == 2) {
                                    long value4 = Terrain.MakeBlockValue(contents, 0, StairsBlock.SetRotation(0, CellFace.Point3ToFace(p)));
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, value4);
                                }
                            }
                            else if (num17 < 0.4f) {
                                chunk.SetCellValueFast(num23 + p2.X, num21 - 1, num24 + p2.Z, Terrain.MakeBlockValue(contents2));
                                chunk.SetCellValueFast(num23 - p2.X, num21 - 1, num24 - p2.Z, Terrain.MakeBlockValue(contents2));
                                if (num22 == -1) {
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, Terrain.MakeBlockValue(contents2));
                                }
                                if (num22 == 2) {
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, Terrain.MakeBlockValue(contents2));
                                }
                            }
                            else if (num17 < 0.6f) {
                                if (num22 == 0
                                    || num22 == 1) {
                                    chunk.SetCellValueFast(
                                        num23 + p2.X,
                                        num21 - 1,
                                        num24 + p2.Z,
                                        Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.Point3ToFace(p2))
                                    );
                                    chunk.SetCellValueFast(
                                        num23 - p2.X,
                                        num21 - 1,
                                        num24 - p2.Z,
                                        Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.OppositeFace(CellFace.Point3ToFace(p2)))
                                    );
                                }
                                if (num22 == -1) {
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, Terrain.MakeBlockValue(BlockIds.Torch, 0, CellFace.OppositeFace(num9)));
                                }
                                if (num22 == 2) {
                                    chunk.SetCellValueFast(num23, num21 - 1, num24, Terrain.MakeBlockValue(BlockIds.Torch, 0, num9));
                                }
                            }
                        }
                        break;
                    IL_06ac:;
                    }
                }
            }
        }

        public virtual void GenerateCairns(TerrainColumn chunk) {
            int num = 190;
            Point2 point = default;
            for (int i = 0; i < 16; i++) {
                for (int j = 0; j < 16; j++) {
                    if (Terrain.ExtractContents(chunk.GetCellValueFast(i, num, j)) == BuiltInBlocks.Air) {
                        continue;
                    }
                    for (int k = num + 1; k < 256; k++) {
                        if (Terrain.ExtractContents(chunk.GetCellValueFast(i, k, j)) == BuiltInBlocks.Air) {
                            num = k;
                            point = new Point2(i, j);
                            break;
                        }
                    }
                }
            }
            if (num >= 190 /*&& num <= 255 */
                && point.X >= 1
                && point.X < 15
                && point.Y >= 1
                && point.Y < 15) {
                int data = Math.Clamp((int)(4f * MathUtils.LinearStep(190f, 256f, num)), 0, 3);
                chunk.SetCellValueFast(point.X, num, point.Y, Terrain.MakeBlockValue(BlockIds.Cairn, 0, data));
            }
        }
    }
}
