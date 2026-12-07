using Engine;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    byte[] m_parkedSectionScratch;

    bool TryLoadLocalSections(TerrainColumn column) {
        ISectionTerrainContentsGenerator generator = m_subsystemTerrain.TerrainContentsGenerator as ISectionTerrainContentsGenerator;
        VoxelSectionArchive parked = column.ParkedSections;
        if (generator == null && parked == null) {
            return false;
        }

        TerrainStore serializer = m_subsystemTerrain.TerrainSerializer;
        lock (column.SectionMutationLock) {
            if (!column.UsesLocalSectionStreaming) {
                if (!serializer.TryLoadColumnMetadata(column)) {
                    generator.GenerateColumnMetadata(column);
                }
                else if (generator is FlatTerrainGenerator flatGenerator) {
                    ResolveFlatShaftTops(column, serializer, flatGenerator, pending: null);
                }
                column.UsesLocalSectionStreaming = true;
            }

            uint requested = column.RequestedSectionMask;
            uint incoming = requested & ~column.ResidentSectionMask;
            RefreshPendingFlatShaftTops(column);
            EvictLocalSections(column, serializer, requested);
            uint toGenerate = 0;
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                uint bit = 1u << sectionY;
                if ((incoming & bit) == 0) {
                    continue;
                }

                if (parked != null) {
                    if (!parked.TryRestore(sectionY, out VoxelChunk cached)) {
                        throw new InvalidOperationException("地形列缺少已准备的高度分段。");
                    }
                    SetLocalSection(column, sectionY, cached);
                    parked.Release(sectionY);
                }
                else {
                    Point3 coordinates = new(column.Coords.X, sectionY, column.Coords.Y);
                    if (!serializer.TryLoadSection(coordinates, out VoxelChunk stored)) {
                        toGenerate |= bit;
                        continue;
                    }
                    SetLocalSection(column, sectionY, stored);
                    column.RestoredSectionMask |= bit;
                }
            }
            if (toGenerate != 0) {
                generator.GenerateSections(column, toGenerate);
                column.ResidentSectionMask |= toGenerate;
            }
            return true;
        }
    }

    void RefreshPendingFlatShaftTops(TerrainColumn column) {
        if (column.PendingFlatTopShafts is not { Count: > 0 } pending
            || m_subsystemTerrain.TerrainContentsGenerator is not FlatTerrainGenerator generator) {
            return;
        }
        ResolveFlatShaftTops(column, m_subsystemTerrain.TerrainSerializer, generator, pending);
        pending.Clear();
    }

    void ResolveFlatShaftTops(TerrainColumn column, TerrainStore serializer, FlatTerrainGenerator generator, HashSet<byte> pending) {
        const int shaftCount = TerrainColumn.Size * TerrainColumn.Size;
        Span<short> highestBlocks = stackalloc short[shaftCount];
        int remaining = shaftCount;
        if (pending == null) {
            highestBlocks.Clear();
        }
        else {
            highestBlocks.Fill(-1);
            foreach (byte index in pending) {
                highestBlocks[index] = 0;
            }
            remaining = pending.Count;
        }

        Span<byte> offsets = stackalloc byte[shaftCount];
        Span<bool> land = stackalloc bool[shaftCount];
        bool landSampled = false;
        for (int section = TerrainColumn.SlicesCount - 1; section >= 0 && remaining > 0; section--) {
            VoxelChunk resident = null;
            if ((column.ResidentSectionMask & (1u << section)) != 0) {
                resident = column.GetStoredVoxelChunk(section);
                if (resident == null) {
                    continue;
                }
            }
            else {
                Point3 coordinates = new(column.Coords.X, section, column.Coords.Y);
                if (!serializer.TryCopySectionTopOffsets(coordinates, offsets)) {
                    if (!landSampled) {
                        generator.SampleLand(column.Origin, land);
                        landSampled = true;
                    }
                    // 缺记录才用生成规则。存档明确保存的空气仍然是空气。
                    generator.CopyNaturalTopmostBlockOffsets(section, land, offsets);
                }
            }

            int bottomY = section * VoxelChunk.Size;
            for (int index = 0; index < shaftCount; index++) {
                if (highestBlocks[index] != 0) {
                    continue;
                }
                int offset = resident == null ? offsets[index] : resident.FindTopmostBlock(index % TerrainColumn.Size, index / TerrainColumn.Size) + 1;
                if (offset != 0) {
                    highestBlocks[index] = (short)(bottomY + offset);
                    remaining--;
                }
            }
        }

        // 全部候选分段验证通过后，才发布顶高。存档故障可保留原值并重试。
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                int height = highestBlocks[x + z * TerrainColumn.Size];
                int top = Math.Max(0, height - 1);
                if (height >= 0 && column.GetTopHeightFast(x, z) != top) {
                    column.SetTopHeightFast(x, z, top);
                    if (NetworkManager.IsServerRunning) {
                        RecordNetworkShaftChange(column, x, z);
                    }
                }
            }
        }
    }

    static void SetLocalSection(TerrainColumn column, int sectionY, VoxelChunk section) {
        column.SetGeneratedSection(sectionY, section);
        column.ResidentSectionMask |= 1u << sectionY;
        column.GeneratedSliceContentsHashes[sectionY] = 0;
    }

    void EvictLocalSections(TerrainColumn column, TerrainStore serializer, uint requested) {
        uint evicted = column.ResidentSectionMask & ~requested;
        if (evicted == 0) {
            return;
        }
        serializer.SaveResidentSections(column, evicted);
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            uint bit = 1u << sectionY;
            if ((evicted & bit) == 0) {
                continue;
            }
            if (column.ParkedSections is VoxelSectionArchive parked) {
                m_parkedSectionScratch ??= new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
                parked.Park(sectionY, column.GetStoredVoxelChunk(sectionY), m_parkedSectionScratch);
            }
            else {
                column.RestoredSectionMask &= ~bit;
            }
            column.ClearGeneratedSection(sectionY);
            column.ResidentSectionMask &= ~bit;
        }
    }

    void ParkSectionsAfterGeneration(TerrainColumn column) {
        lock (column.SectionMutationLock) {
            if (column.UsesLocalSectionStreaming) {
                return;
            }
            column.ParkedSections = new VoxelSectionArchive(column.Coords, 0, TerrainColumn.SlicesCount);
            column.UsesLocalSectionStreaming = true;
            column.ResidentSectionMask = (1u << TerrainColumn.SlicesCount) - 1;
            EvictLocalSections(column, m_subsystemTerrain.TerrainSerializer, column.RequestedSectionMask);
        }
    }
}
