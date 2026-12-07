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
            Random random = new(m_seed + chunk.Coords.X + 101 * chunk.Coords.Y);
            Block air = m_registry.Blocks[BuiltInBlocks.Air];
            // 内置空气的透明性与单元格无关。模组空气仍逐格判断透明性。
            bool skipAir = air?.GetType() == typeof(AirBlock) && air.Properties.Appearance.IsTransparent;
            int searchCeiling = skipAir ? FindSurfaceSearchCeiling(chunk) : SurfaceSearchCeiling;
            if (searchCeiling < 0) {
                return 0;
            }
            int count = 0;
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    int worldX = x + chunk.Origin.X;
                    int worldZ = z + chunk.Origin.Y;
                    int startY = skipAir ? chunk.CalculateTopmostCellHeight(x, z, searchCeiling) : searchCeiling;
                    int index = TerrainColumn.CalculateCellIndex(x, startY, z);
                    for (int y = startY; y >= 0; y--, index--) {
                        long cellValue = chunk.GetCellValueFast(index);
                        int blockId = Terrain.ExtractContents(cellValue);
                        if (m_registry.Blocks[blockId].IsTransparent_(cellValue)) {
                            continue;
                        }

                        float mountainRange = CalculateMountainRangeFactor(worldX, worldZ);
                        int shaft = chunk.GetShaftValueFast(x, z);
                        int temperature = Terrain.ExtractTemperature(shaft);
                        int humidity = Terrain.ExtractHumidity(shaft);
                        int surfaceBlock;
                        if (blockId == BlockIds.Sandstone) {
                            surfaceBlock = temperature > 4 && temperature < 7 ? BlockIds.Gravel : BlockIds.Sand;
                        }
                        else {
                            int temperatureBand = temperature / 4;
                            int blockAbove = y < SurfaceSearchCeiling ? chunk.GetCellContentsFast(x, y + 1, z) : BuiltInBlocks.Air;
                            surfaceBlock = y > 120 && SubsystemWeather.IsPlaceFrozen(temperature, y) ? BlockIds.Ice :
                                (y < 66 || y == 84 + temperatureBand || y == 103 + temperatureBand) && humidity == 9 && temperature % 6 == 1 ? BlockIds.Limestone :
                                blockAbove != BlockIds.Water || humidity <= 8 || humidity % 2 != 0 || temperature % 3 != 0 ? BlockIds.Dirt : BlockIds.Clay;
                        }
                        int thickness;
                        if (surfaceBlock == BlockIds.Ice) {
                            thickness = (int)Math.Clamp(1f * -temperature, 1f, 7f);
                        }
                        else {
                            float heightFactor = MathUtils.Saturate((y - 100f) * 0.05f);
                            float surfaceFactor = MathUtils.Saturate(
                                MathUtils.Saturate((mountainRange - 0.9f) / 0.1f) - MathUtils.Saturate((humidity - 3f) / 12f) + TGSurfaceMultiplier * heightFactor
                            );
                            int minThickness = (int)MathUtils.Lerp(4f, 0f, surfaceFactor);
                            int maxThickness = (int)MathUtils.Lerp(7f, 0f, surfaceFactor);
                            thickness = MathUtils.Min(random.Int(minThickness, maxThickness), y);
                        }
                        if (thickness > 0) {
                            placements[count++] = new SurfacePlacement(x, z, y + 1 - thickness, y, Terrain.ReplaceContents(surfaceBlock));
                        }
                        break;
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
            if (clearTop) {
                VoxelChunk ceiling = chunk.GetStoredVoxelChunk(TerrainColumn.SlicesCount - 1);
                clearTop = ceiling != null && (!ceiling.TryGetUniformValue(out VoxelValue value) || value != default);
            }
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
            int searchCeiling = FindSurfaceSearchCeiling(chunk);
            if (searchCeiling < 0) {
                return 0;
            }
            int count = 0;
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int z = 0; z < TerrainColumn.Size; z++) {
                    // 跳过列顶预留层，积雪仍可落在这一层。
                    int y = chunk.CalculateTopmostCellHeight(x, z, searchCeiling);
                    long value = chunk.GetCellValueFast(x, y, z);
                    int blockId = Terrain.ExtractContents(value);
                    if (blockId == BuiltInBlocks.Air || !SubsystemWeather.IsPlaceFrozen(chunk.GetTemperatureFast(x, z), y)) {
                        continue;
                    }

                    int worldX = x + chunk.Origin.X;
                    int worldZ = z + chunk.Origin.Y;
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
