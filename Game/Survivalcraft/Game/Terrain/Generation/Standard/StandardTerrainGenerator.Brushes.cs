using System.Runtime.CompilerServices;
using Engine;

namespace Game {
    public partial class StandardTerrainGenerator {
        const int FeatureBrushOriginY = TerrainColumn.Height / 2;

        // 注册表仍被世界引用时保留编译笔刷。同一快照并发创建世界时只编译一次。
        static readonly ConditionalWeakTable<BlockRegistrySnapshot, Lazy<BrushLibrary>> s_brushLibraries = new();

        static BrushLibrary GetBrushLibrary(BlockRegistrySnapshot registry) =>
            s_brushLibraries.GetValue(registry, static snapshot => new Lazy<BrushLibrary>(() => CompileBrushLibrary(snapshot))).Value;

        static BrushLibrary CompileBrushLibrary(BlockRegistrySnapshot registry) {
            BrushLibrary library = new(registry.BuiltIn);
            ModsManager.HookAction("OnTerrainBrushesCreated", static loader => loader.OnTerrainBrushesCreated());
            return library;
        }

        sealed class BrushLibrary {
            readonly TerrainBrush[] m_coalBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_ironBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_copperBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_saltpeterBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_sulphurBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_diamondBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_germaniumBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_dirtPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_gravelPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_limestonePocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_clayPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_sandPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_basaltPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_granitePocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[] m_waterPocketBrushes = new TerrainBrush[12];
            readonly TerrainBrush[] m_magmaPocketBrushes = new TerrainBrush[16];
            readonly TerrainBrush[][] m_caveBrushesByType = new TerrainBrush[7][];

            internal ReadOnlySpan<TerrainBrush> CoalBrushes => m_coalBrushes;
            internal ReadOnlySpan<TerrainBrush> IronBrushes => m_ironBrushes;
            internal ReadOnlySpan<TerrainBrush> CopperBrushes => m_copperBrushes;
            internal ReadOnlySpan<TerrainBrush> SaltpeterBrushes => m_saltpeterBrushes;
            internal ReadOnlySpan<TerrainBrush> SulphurBrushes => m_sulphurBrushes;
            internal ReadOnlySpan<TerrainBrush> DiamondBrushes => m_diamondBrushes;
            internal ReadOnlySpan<TerrainBrush> GermaniumBrushes => m_germaniumBrushes;
            internal ReadOnlySpan<TerrainBrush> DirtPocketBrushes => m_dirtPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> GravelPocketBrushes => m_gravelPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> LimestonePocketBrushes => m_limestonePocketBrushes;
            internal ReadOnlySpan<TerrainBrush> ClayPocketBrushes => m_clayPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> SandPocketBrushes => m_sandPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> BasaltPocketBrushes => m_basaltPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> GranitePocketBrushes => m_granitePocketBrushes;
            internal ReadOnlySpan<TerrainBrush> WaterPocketBrushes => m_waterPocketBrushes;
            internal ReadOnlySpan<TerrainBrush> MagmaPocketBrushes => m_magmaPocketBrushes;
            internal int CaveTypeCount => m_caveBrushesByType.Length;

            internal ReadOnlySpan<TerrainBrush> GetCaveBrushes(int type) => m_caveBrushesByType[type];

            public BrushLibrary(BuiltInBlocks.Indices blockIds) {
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
                    m_coalBrushes[i] = terrainBrush;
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
                    m_ironBrushes[l] = terrainBrush2;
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
                    m_copperBrushes[num5] = terrainBrush3;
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
                    m_saltpeterBrushes[num10] = terrainBrush4;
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
                    m_sulphurBrushes[num15] = terrainBrush5;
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
                    m_diamondBrushes[num20] = terrainBrush6;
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
                    m_germaniumBrushes[num25] = terrainBrush7;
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
                    m_dirtPocketBrushes[num30] = terrainBrush8;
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
                    m_gravelPocketBrushes[num35] = terrainBrush9;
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
                    m_limestonePocketBrushes[num40] = terrainBrush10;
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
                    m_clayPocketBrushes[num45] = terrainBrush11;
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
                    m_sandPocketBrushes[num50] = terrainBrush12;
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
                    m_basaltPocketBrushes[num55] = terrainBrush13;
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
                    m_granitePocketBrushes[num60] = terrainBrush14;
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
                    m_waterPocketBrushes[num65] = terrainBrush15;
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
                    m_magmaPocketBrushes[num73] = terrainBrush16;
                }
                for (int num82 = 0; num82 < 7; num82++) {
                    m_caveBrushesByType[num82] = new TerrainBrush[3];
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
                        m_caveBrushesByType[num82][num83] = terrainBrush17;
                    }
                }
            }
        }
    }
}
