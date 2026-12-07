using System.Numerics;
using Engine;
using Engine.Voxels;

namespace Game;

public partial class StandardTerrainGenerator {
    // 调用方提供尚未发布的空列。失败时丢弃临时列，按常规生成流程重试。
    internal bool TryGenerateSimpleSections(TerrainColumn temporaryColumn, uint requestedSections, Span<byte> archiveScratch,
        out VoxelSectionArchive archive) {
        archive = null;
        requestedSections &= AllBaseSections;
        if (requestedSections == 0 || requestedSections == AllBaseSections || TGCavesAndPockets || TGExtras
            || GetType() != typeof(StandardTerrainGenerator) || !HasDefaultGenerationSteps()) {
            return false;
        }

        GenerateSurfaceParameters(temporaryColumn, 0, 0, TerrainColumn.Size, TerrainColumn.Size);
        PreparedColumn prepared = PrepareColumn(temporaryColumn);
        Span<VoxelValue> lowerRock = stackalloc VoxelValue[TerrainColumn.SlicesCount];
        uint independentSections = FindIndependentRockSections(temporaryColumn, prepared, lowerRock);
        if ((independentSections & ~requestedSections) == 0) {
            return false;
        }

        int divider = BitOperations.Log2(independentSections) + 1;
        Point2 coordinates = temporaryColumn.Coords;
        temporaryColumn.SetGeneratedSection(divider, new VoxelChunk(new Point3(coordinates.X, divider, coordinates.Y), lowerRock[divider]));
        GenerateBaseSections(temporaryColumn, AllBaseSections & ~(independentSections | (1u << divider)), prepared);
        GenerateChunkContentsPass3(temporaryColumn);
        GenerateChunkContentsPass4(temporaryColumn);

        VoxelSectionArchive completed = new(coordinates, 0, TerrainColumn.SlicesCount);
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            uint bit = 1u << sectionY;
            bool independent = (independentSections & bit) != 0;
            if ((requestedSections & bit) != 0) {
                if (independent) {
                    temporaryColumn.SetGeneratedSection(sectionY, new VoxelChunk(new Point3(coordinates.X, sectionY, coordinates.Y), lowerRock[sectionY]));
                }
            }
            else if (independent) {
                completed.ParkUniform(sectionY, lowerRock[sectionY]);
            }
            else {
                completed.Park(sectionY, temporaryColumn.GetStoredVoxelChunk(sectionY), archiveScratch);
                temporaryColumn.ClearGeneratedSection(sectionY);
            }
        }
        archive = completed;
        return true;
    }

    uint FindIndependentRockSections(TerrainColumn column, PreparedColumn prepared, Span<VoxelValue> lowerRock) {
        // 石堆从固定高度搜索。该高度及更高分段继续参与原顺序的生成。
        int highestDivider = CairnMinimumY >> VoxelChunk.SizeBits;
        Span<float> planes = stackalloc float[SamplesPerPlane * PlanesPerSection];
        DensitySettings settings = GetDensitySettings();
        int oceanLevel = OceanLevel;
        uint independentSections = 0;
        for (int sectionY = 1; sectionY <= highestDivider; sectionY++) {
            int bottomY = sectionY * VoxelChunk.Size;
            SampleBaseSectionDensity(column.Origin, bottomY, prepared.Density, settings, planes, sectionY > 1, s_fullDensityArea);
            if (!TryClassifyUniformSection(bottomY, oceanLevel, planes, prepared.MaterialBounds, out VoxelValue value)
                || !IsOpaqueBaseRock(value)) {
                break;
            }
            lowerRock[sectionY] = value;
            if (sectionY > 1) {
                // 只省略完整岩层下方的段。地表替换最多 7 格，流体无法穿过剩余的底部岩层。
                independentSections |= 1u << (sectionY - 1);
            }
        }
        return independentSections;
    }

    bool IsOpaqueBaseRock(VoxelValue value) {
        Block rock = m_registry.Blocks[value.BlockId];
        return value.BlockId != BuiltInBlocks.Air && m_registry.FluidBlocks[value.BlockId] == null
            && (rock?.GetType() == typeof(CubeBlock) || rock?.GetType() == typeof(PaintedCubeBlock))
            && !rock.IsTransparent_((long)value.Packed);
    }
}
