using Engine;
using Engine.Voxels;

namespace Game {
    public class FlatTerrainGenerator : ISectionTerrainContentsGenerator {

        readonly BlockRegistrySnapshot m_registry;

        public WorldSettings m_worldSettings;

        public Vector2 m_oceanCorner;

        public Vector2? m_islandSize;

        public Vector2 m_shoreRoughnessFrequency;

        public Vector2 m_shoreRoughnessAmplitude;

        public Vector2 m_shoreRoughnessOctaves;

        public float[] m_shoreRoughnessOffset = new float[4];

        public int OceanLevel => m_worldSettings.TerrainRules.TerrainLevel + m_worldSettings.TerrainRules.SeaLevelOffset;

        public FlatTerrainGenerator(SubsystemTerrain subsystemTerrain) {
            m_registry = subsystemTerrain.RuntimeServices.BlockRegistry;
            SubsystemGameInfo subsystemGameInfo = subsystemTerrain.Project.FindSubsystem<SubsystemGameInfo>(true);
            m_worldSettings = subsystemGameInfo.WorldSettings;
            m_oceanCorner = new Vector2(-199f, -199f);
            m_islandSize = m_worldSettings.TerrainRules.TerrainGenerationMode == TerrainGenerationMode.FlatIsland
                ? new Vector2?(m_worldSettings.TerrainRules.IslandSize)
                : null;
            m_shoreRoughnessAmplitude.X = MathF.Pow(m_worldSettings.TerrainRules.ShoreRoughness, 2f)
                * (m_islandSize.HasValue ? Math.Min(4f * m_islandSize.Value.X, 400f) : 400f);
            m_shoreRoughnessAmplitude.Y = MathF.Pow(m_worldSettings.TerrainRules.ShoreRoughness, 2f)
                * (m_islandSize.HasValue ? Math.Min(4f * m_islandSize.Value.Y, 400f) : 400f);
            m_shoreRoughnessFrequency = MathUtils.Lerp(0.5f, 1f, m_worldSettings.TerrainRules.ShoreRoughness) * new Vector2(1f) / m_shoreRoughnessAmplitude;
            m_shoreRoughnessOctaves.X = (int)Math.Clamp(MathF.Log(1f / m_shoreRoughnessFrequency.X) / MathF.Log(2f) - 1f, 1f, 7f);
            m_shoreRoughnessOctaves.Y = (int)Math.Clamp(MathF.Log(1f / m_shoreRoughnessFrequency.Y) / MathF.Log(2f) - 1f, 1f, 7f);
            Random random = new(subsystemGameInfo.WorldSeed);
            m_shoreRoughnessOffset[0] = random.Float(-2000f, 2000f);
            m_shoreRoughnessOffset[1] = random.Float(-2000f, 2000f);
            m_shoreRoughnessOffset[2] = random.Float(-2000f, 2000f);
            m_shoreRoughnessOffset[3] = random.Float(-2000f, 2000f);
        }

        public Vector3 FindCoarseSpawnPosition() {
            for (int i = -400; i <= 400; i += 10) {
                for (int j = -400; j <= 400; j += 10) {
                    Vector2 vector = m_oceanCorner + new Vector2(i, j);
                    float num = CalculateOceanShoreDistance(vector.X, vector.Y);
                    if (num >= 1f
                        && num <= 20f) {
                        return new Vector3(vector.X, CalculateHeight(vector.X, vector.Y), vector.Y);
                    }
                }
            }
            return new Vector3(m_oceanCorner.X, CalculateHeight(m_oceanCorner.X, m_oceanCorner.Y), m_oceanCorner.Y);
        }

        public void GenerateColumnMetadata(TerrainColumn chunk) => GenerateColumnMetadataAndSections(chunk, 0);

        internal void GenerateColumnMetadataAndSections(TerrainColumn chunk, uint mask) {
            Span<bool> land = stackalloc bool[TerrainColumn.Size * TerrainColumn.Size];
            SampleLand(chunk.Origin, land);
            GenerateColumnMetadata(chunk, land);
            if (mask != 0) {
                GenerateSections(chunk, mask, land);
            }
        }

        void GenerateColumnMetadata(TerrainColumn chunk, ReadOnlySpan<bool> land) {
            int temperature = CalculateTemperature(chunk.Origin.X, chunk.Origin.Y);
            int humidity = CalculateHumidity(chunk.Origin.X, chunk.Origin.Y);
            int climate = Terrain.ReplaceTemperature(Terrain.ReplaceHumidity(0, humidity), temperature);
            Span<VoxelValue> profile = stackalloc VoxelValue[TerrainColumn.Height];
            int landShaft = CalculateNaturalShaft(climate, profile, isLand: true);
            int oceanShaft = CalculateNaturalShaft(climate, profile, isLand: false);
            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int x = 0; x < TerrainColumn.Size; x++) {
                    chunk.SetShaftValueFast(x, z, land[x + z * TerrainColumn.Size] ? landShaft : oceanShaft);
                }
            }
        }

        int CalculateNaturalShaft(int climate, Span<VoxelValue> profile, bool isLand) {
            FillSectionProfile(0, profile, isLand);
            int top = TerrainColumn.HeightMinusOne;
            while (top > 0 && profile[top].BlockId == BuiltInBlocks.Air) {
                top--;
            }

            int bottom = 0;
            int bottomLimit = Math.Min(top + 1, TerrainColumn.HeightMinusOne);
            while (bottom < bottomLimit && !IsTransparent(profile[bottom])) {
                bottom++;
            }

            // 以最大天光计算天然剖面的照明边界。运行时另按时刻调整光照强度。
            int remainingLight = VoxelValue.MaximumLight;
            int firstLit = top + 1;
            for (int y = top; y >= bottom; y--) {
                VoxelValue cell = profile[y];
                if (cell.BlockId != BuiltInBlocks.Air) {
                    Block block = m_registry.Blocks[cell.BlockId];
                    if (block == null || !block.IsTransparent_((long)cell.Packed)
                        || block.Properties.Lighting.LightAttenuation >= remainingLight) {
                        break;
                    }
                    remainingLight -= block.Properties.Lighting.LightAttenuation;
                }
                firstLit = y;
            }

            int heights = Terrain.ReplaceBottomHeight(Terrain.ReplaceTopHeight(climate, top), bottom);
            return Terrain.ReplaceSunlightHeight(heights, Math.Min(firstLit, TerrainColumn.HeightMinusOne));
        }

        bool IsTransparent(VoxelValue cell) => cell.BlockId == BuiltInBlocks.Air
            || m_registry.Blocks[cell.BlockId]?.IsTransparent_((long)cell.Packed) == true;

        public void GenerateSections(TerrainColumn chunk, uint mask) {
            mask &= (1u << TerrainColumn.SlicesCount) - 1;
            if (mask == 0) {
                return;
            }
            Span<bool> land = stackalloc bool[TerrainColumn.Size * TerrainColumn.Size];
            if (!IsAboveTerrain(System.Numerics.BitOperations.TrailingZeroCount(mask))) {
                SampleLand(chunk.Origin, land);
            }
            GenerateSections(chunk, mask, land);
        }

        void GenerateSections(TerrainColumn chunk, uint mask, ReadOnlySpan<bool> land) {
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                if ((mask & (1u << sectionY)) == 0) {
                    continue;
                }
                Point3 coordinates = new(chunk.Coords.X, sectionY, chunk.Coords.Y);
                VoxelChunk section = GenerateSection(coordinates, land);
                if (section == null) {
                    chunk.ClearGeneratedSection(sectionY);
                }
                else {
                    chunk.WriteGeneratedSection(section);
                }
            }
        }

        public VoxelChunk GenerateSection(Point3 coordinates) {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)coordinates.Y), (uint)TerrainColumn.SlicesCount);
            if (IsAboveTerrain(coordinates.Y)) {
                return null;
            }
            Span<bool> land = stackalloc bool[TerrainColumn.Size * TerrainColumn.Size];
            SampleLand(new Point2(coordinates.X, coordinates.Z) * TerrainColumn.Size, land);
            return GenerateSection(coordinates, land);
        }

        internal bool IsAboveTerrain(int sectionY) => sectionY * VoxelChunk.Size > Math.Max(1, Math.Max(m_worldSettings.TerrainRules.TerrainLevel, OceanLevel));

        internal void SampleLand(Point2 origin, Span<bool> land) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int x = 0; x < TerrainColumn.Size; x++) {
                    land[x + z * TerrainColumn.Size] = CalculateOceanShoreDistance(origin.X + x, origin.Y + z) >= 0f;
                }
            }
        }

        internal void CopyNaturalTopmostBlockOffsets(int sectionY, ReadOnlySpan<bool> land, Span<byte> destination) {
            byte landTop = FindNaturalTopmostBlockOffset(sectionY, isLand: true);
            byte oceanTop = FindNaturalTopmostBlockOffset(sectionY, isLand: false);
            for (int index = 0; index < destination.Length; index++) {
                destination[index] = land[index] ? landTop : oceanTop;
            }
        }

        byte FindNaturalTopmostBlockOffset(int sectionY, bool isLand) {
            int bottomY = sectionY * VoxelChunk.Size;
            for (int localY = VoxelChunk.Size - 1; localY >= 0; localY--) {
                if (BlockAtHeight(bottomY + localY, isLand) != BuiltInBlocks.Air) {
                    return (byte)(localY + 1);
                }
            }
            return 0;
        }

        VoxelChunk GenerateSection(Point3 coordinates, ReadOnlySpan<bool> land) {
            if (IsAboveTerrain(coordinates.Y)) {
                return null;
            }
            Span<VoxelValue> landProfile = stackalloc VoxelValue[VoxelChunk.Size];
            Span<VoxelValue> oceanProfile = stackalloc VoxelValue[VoxelChunk.Size];
            FillSectionProfile(coordinates.Y * VoxelChunk.Size, landProfile, isLand: true);
            FillSectionProfile(coordinates.Y * VoxelChunk.Size, oceanProfile, isLand: false);
            FlatSectionSource source = new(land, landProfile, oceanProfile);
            return VoxelDensityGenerator.GenerateSection(coordinates, ref source);
        }

        void FillSectionProfile(int bottomY, Span<VoxelValue> values, bool isLand) {
            for (int localY = 0; localY < values.Length; localY++) {
                int worldY = bottomY + localY;
                int block = BlockAtHeight(worldY, isLand);
                int data = 0;
                if (block != BuiltInBlocks.Air && m_registry.FluidBlocks[block] != null) {
                    // 液顶通过同一列的生成规则判断，邻接 Y 段无需先生成。
                    if (worldY == TerrainColumn.HeightMinusOne || BlockAtHeight(worldY + 1, isLand) != block) {
                        data = FluidBlock.SetIsTop(data, true);
                    }
                }
                values[localY] = new VoxelValue(block, data: data);
            }
        }

        int BlockAtHeight(int y, bool isLand) {
            int terrainLevel = m_worldSettings.TerrainRules.TerrainLevel;
            int terrainBlock = m_worldSettings.TerrainRules.TerrainBlockIndex;
            BuiltInBlocks.Indices blockIds = m_registry.BuiltIn;
            if (y < 2 && terrainLevel > 0) {
                return blockIds.Bedrock;
            }
            if (isLand) {
                if (y < terrainLevel) {
                    return terrainBlock == blockIds.Grass ? blockIds.Dirt : terrainBlock;
                }
                if (y == terrainLevel) {
                    return terrainBlock;
                }
            }
            return y <= OceanLevel ? m_worldSettings.TerrainRules.TerrainOceanBlockIndex : BuiltInBlocks.Air;
        }

        readonly ref struct FlatSectionSource : IVoxelSectionSource {
            readonly ReadOnlySpan<bool> m_land;
            readonly ReadOnlySpan<VoxelValue> m_landProfile;
            readonly ReadOnlySpan<VoxelValue> m_oceanProfile;

            public FlatSectionSource(ReadOnlySpan<bool> land, ReadOnlySpan<VoxelValue> landProfile, ReadOnlySpan<VoxelValue> oceanProfile) {
                m_land = land;
                m_landProfile = landProfile;
                m_oceanProfile = oceanProfile;
            }

            public VoxelValue SampleCell(Point3 localCell) =>
                (m_land[localCell.X + localCell.Z * TerrainColumn.Size] ? m_landProfile : m_oceanProfile)[localCell.Y];
        }

        public float CalculateOceanShoreDistance(float x, float z) {
            float x2 = 0f;
            float x3 = 0f;
            float y = 0f;
            float y2 = 0f;
            if (m_shoreRoughnessAmplitude.X > 0f) {
                x2 = m_shoreRoughnessAmplitude.X
                    * SimplexNoise.OctavedNoise(z + m_shoreRoughnessOffset[0], m_shoreRoughnessFrequency.X, (int)m_shoreRoughnessOctaves.X, 2f, 0.6f);
                x3 = m_shoreRoughnessAmplitude.X
                    * SimplexNoise.OctavedNoise(z + m_shoreRoughnessOffset[1], m_shoreRoughnessFrequency.X, (int)m_shoreRoughnessOctaves.X, 2f, 0.6f);
            }
            if (m_shoreRoughnessAmplitude.Y > 0f) {
                y = m_shoreRoughnessAmplitude.Y
                    * SimplexNoise.OctavedNoise(x + m_shoreRoughnessOffset[2], m_shoreRoughnessFrequency.Y, (int)m_shoreRoughnessOctaves.Y, 2f, 0.6f);
                y2 = m_shoreRoughnessAmplitude.Y
                    * SimplexNoise.OctavedNoise(x + m_shoreRoughnessOffset[3], m_shoreRoughnessFrequency.Y, (int)m_shoreRoughnessOctaves.Y, 2f, 0.6f);
            }
            Vector2 vector = m_oceanCorner + new Vector2(x2, y);
            Vector2 vector2 = m_oceanCorner + (m_islandSize ?? new Vector2(3.40282347E+38f)) + new Vector2(x3, y2);
            return MathUtils.Min(x - vector.X, vector2.X - x, z - vector.Y, vector2.Y - z);
        }

        public float CalculateHeight(float x, float z) => m_worldSettings.TerrainRules.TerrainLevel;

        public int CalculateTemperature(float x, float z) => Math.Clamp(12 + (int)m_worldSettings.TerrainRules.TemperatureOffset, 0, 15);

        public int CalculateHumidity(float x, float z) => Math.Clamp(12 + (int)m_worldSettings.TerrainRules.HumidityOffset, 0, 15);

        public float CalculateMountainRangeFactor(float x, float z) => 0f;

    }
}
