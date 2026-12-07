using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;

namespace Game {
    public partial class StandardTerrainGenerator {
        const int HorizontalSampleStep = 4;
        const int VerticalSampleStep = 8;
        const int HorizontalSampleCount = VoxelChunk.Size / HorizontalSampleStep + 1;
        const int SamplesPerPlane = HorizontalSampleCount * HorizontalSampleCount;
        const int PlanesPerSection = VoxelChunk.Size / VerticalSampleStep + 1;
        const uint AllBaseSections = (1u << TerrainColumn.SlicesCount) - 1;
        const uint LowerBaseSections = (1u << (TerrainColumn.SlicesCount / 2)) - 1;

        internal readonly record struct DensityColumn(float Height, float Turbulence);
        internal readonly record struct SurfaceMaterials(float SandstoneDepth, float BasaltDepth);
        readonly record struct DensitySettings(float Bias, int InitialSpacing, int Octaves, float Persistence);

        // 弱键允许第一阶段之后被卸载的区块释放准备数据。
        readonly ConditionalWeakTable<TerrainColumn, PreparedColumn> m_preparedColumns = new();

        internal sealed class PreparedColumn(
            StandardTerrainGenerator owner,
            Point2 coordinates,
            DensityColumn[] density,
            SurfaceMaterials[] materials,
            float highestSampledTerrain
        ) {
            internal StandardTerrainGenerator Owner { get; } = owner;
            internal Point2 Coordinates { get; } = coordinates;
            internal ReadOnlySpan<DensityColumn> Density => density;
            internal ReadOnlySpan<SurfaceMaterials> Materials => materials;
            internal float HighestSampledTerrain { get; } = highestSampledTerrain;
        }

        void GenerateLowerBaseSections(TerrainColumn chunk) {
            m_preparedColumns.Remove(chunk);
            PreparedColumn prepared = PrepareColumn(chunk);
            GenerateBaseSections(chunk, LowerBaseSections, prepared);
            m_preparedColumns.Add(chunk, prepared);
        }

        void GenerateUpperBaseSections(TerrainColumn chunk) {
            if (!m_preparedColumns.TryGetValue(chunk, out PreparedColumn prepared)) {
                prepared = PrepareColumn(chunk);
            }
            GenerateBaseSections(chunk, AllBaseSections & ~LowerBaseSections, prepared);
        }

        internal PreparedColumn PrepareColumn(TerrainColumn chunk) {
            DensityColumn[] columns = new DensityColumn[SamplesPerPlane];
            float highestSampledTerrain = float.NegativeInfinity;
            for (int z = 0; z < HorizontalSampleCount; z++) {
                int worldZ = chunk.Origin.Y + z * HorizontalSampleStep;
                for (int x = 0; x < HorizontalSampleCount; x++) {
                    int worldX = chunk.Origin.X + x * HorizontalSampleStep;
                    float mountains = CalculateMountainRangeFactor(worldX, worldZ);
                    float turbulence = TGTurbulenceStrength * MathUtils.Lerp(TGMinTurbulence, 1f, Squish(mountains, TGTurbulenceZero, 1f));
                    float height = CalculateHeight(worldX, worldZ);
                    columns[x + z * HorizontalSampleCount] = new DensityColumn(height, turbulence);
                    highestSampledTerrain = MathF.Max(highestSampledTerrain, height);
                }
            }

            SurfaceMaterials[] materials = new SurfaceMaterials[VoxelChunk.Size * VoxelChunk.Size];
            for (int z = 0; z < VoxelChunk.Size; z++) {
                int worldZ = chunk.Origin.Y + z;
                for (int x = 0; x < VoxelChunk.Size; x++) {
                    int worldX = chunk.Origin.X + x;
                    float mountains = CalculateMountainRangeFactor(worldX, worldZ);
                    int humidity = chunk.GetHumidityFast(x, z);
                    int temperature = chunk.GetTemperatureFast(x, z);
                    float shoreDistance = CalculateOceanShoreDistance(worldX, worldZ);
                    float rockFactor = mountains - 0.01f * humidity;
                    bool sandstone = mountains < 0.97f && (temperature > 8 && humidity < 8 || MathF.Abs(shoreDistance) < 16f);
                    materials[x + z * VoxelChunk.Size] = new SurfaceMaterials(
                        sandstone ? MathUtils.Lerp(100f, 0f, rockFactor) : float.NegativeInfinity,
                        MathUtils.Lerp(300f, 30f, rockFactor));
                }
            }

            return new PreparedColumn(this, chunk.Coords, columns, materials, highestSampledTerrain);
        }

        internal void GenerateBaseSections(TerrainColumn chunk, uint mask, PreparedColumn prepared) {
            if (!ReferenceEquals(prepared.Owner, this) || prepared.Coordinates != chunk.Coords) {
                throw new ArgumentException("准备数据与地形列不匹配。", nameof(prepared));
            }
            float nonAirLimit = MathF.Max(prepared.HighestSampledTerrain, MathF.Max(TGDensityBias, OceanLevel));
            Span<float> densityPlanes = stackalloc float[SamplesPerPlane * PlanesPerSection];
            int previousSection = -2;
            DensitySettings previousSettings = default;
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                if ((mask & (1u << sectionY)) == 0) {
                    continue;
                }
                // 岩面与密度偏置都低于整个分段时，所有采样点密度为负。海面以上可直接清空。
                int bottomY = sectionY * VoxelChunk.Size;
                if (bottomY > nonAirLimit) {
                    chunk.ClearGeneratedSection(sectionY);
                    continue;
                }

                int oceanLevel = OceanLevel;
                int spacing = TGTurbulenceFreq > 0f && TGTurbulenceOctaves > 0
                    ? (int)Math.Clamp(MathF.Round(1f / TGTurbulenceFreq), 1f, 1_000_000_000f) : 0;
                DensitySettings settings = new(TGDensityBias, spacing, TGTurbulenceOctaves, TGTurbulencePersistence);
                bool reuseBottomPlane = sectionY == previousSection + 1 && settings == previousSettings;
                SampleBaseSectionDensity(chunk.Origin, bottomY, prepared.Density, settings, densityPlanes, reuseBottomPlane);
                VoxelChunk section = MaterializeBaseSection(new Point3(chunk.Coords.X, sectionY, chunk.Coords.Y),
                    densityPlanes, prepared.Materials, oceanLevel);
                chunk.SetGeneratedSection(sectionY, section);
                previousSection = sectionY;
                previousSettings = settings;
            }
        }

        void SampleBaseSectionDensity(Point2 origin, int bottomY, ReadOnlySpan<DensityColumn> columns, DensitySettings settings,
            Span<float> planes, bool reuseBottomPlane) {
            if (reuseBottomPlane) {
                // 相邻高度分段共用上一段的最高采样面。跨过未请求的分段后重新采样。
                planes[^SamplesPerPlane..].CopyTo(planes);
            }
            for (int plane = reuseBottomPlane ? 1 : 0; plane < PlanesPerSection; plane++) {
                int worldY = bottomY + plane * VerticalSampleStep;
                int index = plane * SamplesPerPlane;
                for (int z = 0; z < HorizontalSampleCount; z++) {
                    int worldZ = origin.Y + z * HorizontalSampleStep;
                    for (int x = 0; x < HorizontalSampleCount; x++) {
                        int worldX = origin.X + x * HorizontalSampleStep;
                        planes[index++] = SampleDensity(columns[x + z * HorizontalSampleCount], worldX, worldY, worldZ, settings);
                    }
                }
            }
        }

        VoxelChunk MaterializeBaseSection(Point3 coordinates, ReadOnlySpan<float> densityPlanes, ReadOnlySpan<SurfaceMaterials> materials,
            int oceanLevel) {
            SectionDensitySource source = new(this, coordinates.Y * VoxelChunk.Size, densityPlanes, materials, oceanLevel);
            return VoxelDensityGenerator.Generate(coordinates, HorizontalSampleStep, VerticalSampleStep, ref source);
        }

        readonly ref struct SectionDensitySource : IVoxelDensitySource {
            readonly ReadOnlySpan<float> m_densityPlanes;
            readonly ReadOnlySpan<SurfaceMaterials> m_materials;
            readonly VoxelValue m_water;
            readonly VoxelValue m_sandstone;
            readonly VoxelValue m_granite;
            readonly VoxelValue m_basalt;
            readonly int m_originY;
            readonly int m_oceanLevel;

            public SectionDensitySource(StandardTerrainGenerator generator, int originY,
                ReadOnlySpan<float> densityPlanes, ReadOnlySpan<SurfaceMaterials> materials, int oceanLevel) {
                m_densityPlanes = densityPlanes;
                m_materials = materials;
                m_water = new(generator.BlockIds.Water);
                m_sandstone = new(generator.BlockIds.Sandstone);
                m_granite = new(generator.BlockIds.Granite);
                m_basalt = new(generator.BlockIds.Basalt);
                m_originY = originY;
                m_oceanLevel = oceanLevel;
            }

            public float SampleDensity(Point3 position, int sampleX, int sampleZ) =>
                m_densityPlanes[(position.Y - m_originY) / VerticalSampleStep * SamplesPerPlane + sampleX + sampleZ * HorizontalSampleCount];

            public VoxelValue ClassifyCell(Point3 cell, float density) {
                if (density < 0f) {
                    return m_originY + cell.Y <= m_oceanLevel ? m_water : default;
                }
                SurfaceMaterials column = m_materials[cell.X + cell.Z * VoxelChunk.Size];
                if (density < column.SandstoneDepth) {
                    return m_sandstone;
                }
                return density < column.BasaltDepth ? m_granite : m_basalt;
            }
        }

        float SampleDensity(DensityColumn column, int x, int y, int z, DensitySettings settings) {
            float depth = column.Height - y;
            float variation = 0f;
            if (depth > 0f && column.Turbulence != 0f && settings.InitialSpacing != 0) {
                int spacing = settings.InitialSpacing;
                float amplitude = 1f;
                float amplitudeSum = 0f;
                for (int octave = 0; octave < settings.Octaves; octave++) {
                    int seed = unchecked(m_seed + octave * 104729);
                    variation += (float)(2.0 * VoxelNoise.Sample3D(seed, x, y, z, spacing) - 1.0) * amplitude;
                    amplitudeSum += amplitude;
                    amplitude *= settings.Persistence;
                    spacing = Math.Max(1, spacing / 4);
                }
                variation = column.Turbulence * MathUtils.Saturate(depth) * variation / amplitudeSum;
            }
            return depth - variation + MathUtils.Max(4f * (settings.Bias - y), 0f);
        }
    }
}
