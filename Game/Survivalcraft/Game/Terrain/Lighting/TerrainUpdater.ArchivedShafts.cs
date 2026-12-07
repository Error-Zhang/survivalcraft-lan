using System.Collections.Immutable;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    void RefreshArchivedShaftHeights(TerrainColumn column, int skyLight) {
        ImmutableArray<Block> blocks = Registry.Blocks;
        VoxelSectionArchive archive = column.ParkedSections;
        bool trackShaftChanges = column.TracksNetworkShaftChanges && NetworkManager.IsServerRunning;
        Span<VoxelValue> cells = stackalloc VoxelValue[VoxelChunk.Size];
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int top = FindArchivedShaftTop(column, archive, x, z);
                int bottom = FindArchivedShaftBottom(column, archive, x, z, top, blocks, cells);
                int lightY = FindArchivedShaftLightBoundary(column, archive, x, z, top, bottom, skyLight, blocks, cells);
                PublishShaftHeights(column, x, z, top, bottom, lightY, trackShaftChanges);
            }
        }
    }

    static int FindArchivedShaftTop(TerrainColumn column, VoxelSectionArchive archive, int x, int z) {
        for (int section = TerrainColumn.SlicesCount - 1; section >= 0; section--) {
            int offset;
            if (column.GetStoredVoxelChunk(section) is VoxelChunk resident) {
                offset = resident.FindTopmostBlock(x, z);
            }
            else if (!archive.TryFindTopmostBlock(section, x, z, out offset)) {
                continue;
            }
            if (offset >= 0) {
                return section * VoxelChunk.Size + offset;
            }
        }
        return 0;
    }

    static int FindArchivedShaftBottom(TerrainColumn column, VoxelSectionArchive archive, int x, int z, int top,
        ImmutableArray<Block> blocks, Span<VoxelValue> cells) {
        int maximumY = Math.Min(top + 1, TerrainColumn.HeightMinusOne);
        for (int sectionBottom = 0; sectionBottom <= maximumY; sectionBottom += VoxelChunk.Size) {
            ReadArchivedShaftSection(column, archive, sectionBottom >> VoxelChunk.SizeBits, x, z, cells);
            int lastOffset = Math.Min(maximumY - sectionBottom, VoxelChunk.Size - 1);
            for (int offset = 0; offset <= lastOffset; offset++) {
                VoxelValue value = cells[offset];
                if (blocks[value.BlockId].IsTransparent_((long)value.Packed)) {
                    return sectionBottom + offset;
                }
            }
        }
        return TerrainColumn.HeightMinusOne;
    }

    static int FindArchivedShaftLightBoundary(TerrainColumn column, VoxelSectionArchive archive, int x, int z, int top,
        int bottom, int light, ImmutableArray<Block> blocks, Span<VoxelValue> cells) {
        int y = top;
        while (light > 0 && y >= bottom) {
            int section = y >> VoxelChunk.SizeBits;
            int sectionBottom = section * VoxelChunk.Size;
            ReadArchivedShaftSection(column, archive, section, x, z, cells);
            int minimumY = Math.Max(bottom, sectionBottom);
            for (; y >= minimumY; y--) {
                VoxelValue value = cells[y - sectionBottom];
                if (value.BlockId != BuiltInBlocks.Air) {
                    Block block = blocks[value.BlockId];
                    int attenuation = block.Properties.Lighting.LightAttenuation;
                    if (!block.IsTransparent_((long)value.Packed) || attenuation >= light) {
                        return y;
                    }
                    light -= attenuation;
                }
            }
        }
        return y;
    }

    static void ReadArchivedShaftSection(TerrainColumn column, VoxelSectionArchive archive, int sectionY, int x, int z,
        Span<VoxelValue> cells) {
        if (column.GetStoredVoxelChunk(sectionY) is VoxelChunk resident) {
            resident.CopyShaft(x, z, cells);
        }
        else if (!archive.TryCopyShaft(sectionY, x, z, cells)) {
            cells.Clear();
        }
    }

    void PublishShaftHeights(TerrainColumn column, int x, int z, int top, int bottom, int lightY, bool trackChanges) {
        int previous = column.GetShaftValueFast(x, z);
        int heights = Terrain.ReplaceBottomHeight(Terrain.ReplaceTopHeight(previous, top), bottom);
        heights = Terrain.ReplaceSunlightHeight(heights, Math.Min(lightY + 1, TerrainColumn.HeightMinusOne));
        if (heights != previous) {
            column.SetShaftValueFast(x, z, heights);
            if (trackChanges) {
                RecordNetworkShaftChange(column, x, z);
            }
        }
    }
}
