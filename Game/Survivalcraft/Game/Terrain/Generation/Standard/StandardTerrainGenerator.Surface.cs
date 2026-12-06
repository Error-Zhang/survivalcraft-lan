using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        public virtual void GenerateSurface(TerrainColumn chunk) {
            Span<SurfacePlacement> placements = stackalloc SurfacePlacement[TerrainColumn.Size * TerrainColumn.Size];
            int count = PrepareSurface(chunk, placements);
            ApplySurface(chunk, AllBaseSections, placements[..count]);
        }

        internal readonly record struct SurfacePlacement(int X, int Z, int BottomY, int TopY, long Value);

        internal int PrepareSurface(TerrainColumn chunk, Span<SurfacePlacement> placements) {
            ArgumentOutOfRangeException.ThrowIfLessThan(placements.Length, TerrainColumn.Size * TerrainColumn.Size);
            Terrain terrain = m_subsystemTerrain.Terrain;
            Random random = new(m_seed + chunk.Coords.X + 101 * chunk.Coords.Y);
            int count = 0;
            for (int i = 0; i < 16; i++) {
                for (int j = 0; j < 16; j++) {
                    int num = i + chunk.Origin.X;
                    int num2 = j + chunk.Origin.Y;
                    int num3 = TerrainColumn.CalculateCellIndex(i, 254, j);
                    int num4 = 254;
                    while (num4 >= 0) {
                        long cellValue = chunk.GetCellValueFast(num3);
                        int num5 = Terrain.ExtractContents(cellValue);
                        if (!m_registry.Blocks[num5].IsTransparent_(cellValue)) {
                            float num6 = CalculateMountainRangeFactor(num, num2);
                            int temperature = terrain.GetTemperature(num, num2);
                            int humidity = terrain.GetHumidity(num, num2);
                            int num7;
                            if (num5 == BlockIds.Sandstone) {
                                num7 = temperature > 4 && temperature < 7 ? BlockIds.Gravel : BlockIds.Sand;
                            }
                            else {
                                int num8 = temperature / 4;
                                int num9 = num4 + 1 < 255 ? chunk.GetCellContentsFast(i, num4 + 1, j) : BuiltInBlocks.Air;
                                num7 = num4 > 120 && SubsystemWeather.IsPlaceFrozen(temperature, num4) ? BlockIds.Ice :
                                    (num4 < 66 || num4 == 84 + num8 || num4 == 103 + num8) && humidity == 9 && temperature % 6 == 1 ? BlockIds.Limestone :
                                    num9 != BlockIds.Water || humidity <= 8 || humidity % 2 != 0 || temperature % 3 != 0 ? BlockIds.Dirt : BlockIds.Clay;
                            }
                            int num10;
                            if (num7 == BlockIds.Ice) {
                                num10 = (int)Math.Clamp(1f * -temperature, 1f, 7f);
                            }
                            else {
                                float num11 = MathUtils.Saturate((num4 - 100f) * 0.05f);
                                float f = MathUtils.Saturate(
                                    MathUtils.Saturate((num6 - 0.9f) / 0.1f) - MathUtils.Saturate((humidity - 3f) / 12f) + TGSurfaceMultiplier * num11
                                );
                                int min = (int)MathUtils.Lerp(4f, 0f, f);
                                int max = (int)MathUtils.Lerp(7f, 0f, f);
                                num10 = MathUtils.Min(random.Int(min, max), num4);
                            }
                            if (num10 > 0) {
                                placements[count++] = new SurfacePlacement(i, j, num4 + 1 - num10, num4, Terrain.ReplaceContents(num7));
                            }
                            break;
                        }
                        num4--;
                        num3--;
                    }
                }
            }
            return count;
        }

        internal static void ApplySurface(TerrainColumn chunk, uint sectionMask, ReadOnlySpan<SurfacePlacement> placements) {
            bool wholeColumn = sectionMask == AllBaseSections;
            foreach (SurfacePlacement placement in placements) {
                int index = TerrainColumn.CalculateCellIndex(placement.X, placement.BottomY, placement.Z);
                for (int y = placement.BottomY; y <= placement.TopY; y++, index++) {
                    if ((wholeColumn || (sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0)
                        && Terrain.ExtractContents(chunk.GetCellValueFast(index)) != BuiltInBlocks.Air) {
                        chunk.SetCellValueFast(index, placement.Value);
                    }
                }
            }
        }

        public virtual void GenerateBedrockAndAir(TerrainColumn chunk) => GenerateBedrockAndAir(chunk, AllBaseSections);

        internal void GenerateBedrockAndAir(TerrainColumn chunk, uint sectionMask) {
            bool writeBedrock = (sectionMask & 1u) != 0;
            bool clearTop = (sectionMask & (1u << (TerrainColumn.SlicesCount - 1))) != 0;
            if (!writeBedrock && !clearTop) {
                return;
            }
            long bedrock = Terrain.MakeBlockValue(BlockIds.Bedrock);
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    if (writeBedrock) {
                        int worldX = x + chunk.Origin.X;
                        int worldZ = z + chunk.Origin.Y;
                        int layers = 2 + (int)(4f * SimplexNoise.OctavedNoise(worldX, worldZ, 0.1f, 1, 1f, 1f));
                        for (int y = 0; y < layers; y++) {
                            chunk.SetCellValueFast(x, y, z, bedrock);
                        }
                    }
                    if (clearTop) {
                        chunk.SetCellValueFast(x, TerrainColumn.HeightMinusOne, z, BuiltInBlocks.Air);
                    }
                }
            }
        }

        public virtual void GenerateSnowAndIce(TerrainColumn chunk) {
            Span<SnowPlacement> placements = stackalloc SnowPlacement[TerrainColumn.Size * TerrainColumn.Size];
            int count = PrepareSnowAndIce(chunk, placements);
            ApplySnowAndIce(chunk, AllBaseSections, placements[..count]);
        }

        internal readonly record struct SnowPlacement(int X, int Z, int SurfaceY, int IceLayers, bool PlaceSnow, bool MarkGrass);

        internal int PrepareSnowAndIce(TerrainColumn chunk, Span<SnowPlacement> placements) {
            ArgumentOutOfRangeException.ThrowIfLessThan(placements.Length, TerrainColumn.Size * TerrainColumn.Size);
            int count = 0;
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int worldX = x + chunk.Origin.X;
                    int worldZ = z + chunk.Origin.Y;
                    for (int y = TerrainColumn.HeightMinusOne - 1; y >= 0; y--) {
                        long value = chunk.GetCellValueFast(x, y, z);
                        int blockId = Terrain.ExtractContents(value);
                        if (blockId == BuiltInBlocks.Air) {
                            continue;
                        }
                        if (!SubsystemWeather.IsPlaceFrozen(chunk.GetTemperatureFast(x, z), y)) {
                            break;
                        }
                        int iceLayers = 0;
                        bool placeSnow = false;
                        if (m_registry.Blocks[blockId] is WaterBlock) {
                            if (CalculateOceanShoreDistance(worldX, worldZ) > -20f) {
                                int limit = 1 + (int)(2f * MathUtils.Sqr(SimplexNoise.OctavedNoise(worldX, worldZ, 0.2f, 1, 2f, 1f)));
                                while (iceLayers < limit && y - iceLayers > 0
                                    && m_registry.Blocks[chunk.GetCellContentsFast(x, y - iceLayers, z)] is WaterBlock) {
                                    iceLayers++;
                                }
                                placeSnow = SubsystemWeather.ShaftHasSnowOnIce(worldX, worldZ);
                            }
                        }
                        else {
                            placeSnow = SubsystemSnowBlockBehavior.CanSupportSnow(m_registry, value);
                        }
                        bool markGrass = blockId == BlockIds.Grass;
                        if (iceLayers > 0 || placeSnow || markGrass) {
                            placements[count++] = new SnowPlacement(x, z, y, iceLayers, placeSnow, markGrass);
                        }
                        break;
                    }
                }
            }
            return count;
        }

        internal void ApplySnowAndIce(TerrainColumn chunk, uint sectionMask, ReadOnlySpan<SnowPlacement> placements) {
            foreach (SnowPlacement placement in placements) {
                for (int layer = 0; layer < placement.IceLayers; layer++) {
                    int y = placement.SurfaceY - layer;
                    if ((sectionMask & (1u << (y >> VoxelChunk.SizeBits))) != 0) {
                        chunk.SetCellValueFast(placement.X, y, placement.Z, BlockIds.Ice);
                    }
                }
                int snowY = placement.SurfaceY + 1;
                if (placement.PlaceSnow && (sectionMask & (1u << (snowY >> VoxelChunk.SizeBits))) != 0) {
                    chunk.SetCellValueFast(placement.X, snowY, placement.Z, BlockIds.Snow);
                }
                if (placement.MarkGrass && (sectionMask & (1u << (placement.SurfaceY >> VoxelChunk.SizeBits))) != 0) {
                    chunk.SetCellValueFast(placement.X, placement.SurfaceY, placement.Z, Terrain.MakeBlockValue(BlockIds.Grass, 0, 1));
                }
            }
        }
    }
}
