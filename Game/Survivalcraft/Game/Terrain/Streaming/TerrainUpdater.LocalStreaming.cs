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
            uint requested = column.RequestedSectionMask;
            uint incoming = requested & ~column.ResidentSectionMask;
            TerrainColumn.SectionBuffer sections = default;
            uint stored = parked == null ? serializer.LoadSections(column.Coords, incoming, sections) : 0;
            if (parked != null) {
                ReadParkedSections(parked, incoming, sections);
            }

            uint toGenerate = parked == null ? incoming & ~stored : 0;
            FlatTerrainGenerator flatGenerator = column.UsesLocalSectionStreaming ? null : generator as FlatTerrainGenerator;
            bool needsMetadata = !column.UsesLocalSectionStreaming && !serializer.TryLoadColumnMetadata(column);
            // 派生生成器仍走接口分派。等待修正的顶高在生成分段前照常处理。
            bool generateFlatColumn = needsMetadata && toGenerate != 0 && flatGenerator?.GetType() == typeof(FlatTerrainGenerator)
                && column.PendingFlatTopShafts is not { Count: > 0 };
            if (needsMetadata) {
                if (!generateFlatColumn) {
                    generator.GenerateColumnMetadata(column);
                }
            }
            else if (flatGenerator != null) {
                ResolveFlatShaftTops(column, serializer, flatGenerator, pending: null);
            }
            RefreshPendingFlatShaftTops(column);

            try {
                if (generateFlatColumn) {
                    flatGenerator.GenerateColumnMetadataAndSections(column, toGenerate);
                }
                else if (toGenerate != 0) {
                    generator.GenerateSections(column, toGenerate);
                }
                EvictLocalSections(column, serializer, requested);
            }
            catch {
                // 生成器可能已填充部分槽位。失败时撤回未发布的分段，保留原驻留区段。
                for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                    if ((toGenerate & (1u << sectionY)) != 0) {
                        column.ClearGeneratedSection(sectionY);
                    }
                }
                throw;
            }

            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                uint bit = 1u << sectionY;
                if ((incoming & bit) == 0) {
                    continue;
                }
                if ((toGenerate & bit) == 0) {
                    column.SetGeneratedSection(sectionY, sections[sectionY]);
                    parked?.Release(sectionY);
                }
                column.InvalidateSectionGeometry(sectionY);
            }
            column.ResidentSectionMask |= incoming;
            column.RestoredSectionMask |= stored;
            column.UsesLocalSectionStreaming = true;
            return true;
        }
    }

    static void ReadParkedSections(VoxelSectionArchive parked, uint incoming, Span<VoxelChunk> sections) {
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            if ((incoming & (1u << sectionY)) != 0 && !parked.TryRestore(sectionY, out sections[sectionY])) {
                throw new InvalidOperationException("地形列缺少已准备的高度分段。");
            }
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
            VoxelChunk sparseResident = null;
            if ((column.ResidentSectionMask & (1u << section)) != 0) {
                VoxelChunk resident = column.GetStoredVoxelChunk(section);
                if (resident == null) {
                    continue;
                }
                if (remaining == shaftCount || resident.TryGetUniformValue(out _)) {
                    resident.CopyTopmostBlockOffsets(offsets);
                }
                else {
                    // 单次编辑通常只需查询一条竖列，避免扫描其它稠密竖列。
                    sparseResident = resident;
                }
            }
            else {
                Point3 coordinates = new(column.Coords.X, section, column.Coords.Y);
                if (!serializer.TryCopySectionTopOffsets(coordinates, offsets)) {
                    if (generator.IsAboveTerrain(section)) {
                        offsets.Clear();
                    }
                    else {
                        if (!landSampled) {
                            generator.SampleLand(column.Origin, land);
                            landSampled = true;
                        }
                        // 缺记录才用生成规则。存档明确保存的空气仍然是空气。
                        generator.CopyNaturalTopmostBlockOffsets(section, land, offsets);
                    }
                }
            }

            int bottomY = section * VoxelChunk.Size;
            for (int index = 0; index < shaftCount; index++) {
                if (highestBlocks[index] != 0) {
                    continue;
                }
                int offset = sparseResident == null
                    ? offsets[index]
                    : sparseResident.FindTopmostBlock(index % TerrainColumn.Size, index / TerrainColumn.Size) + 1;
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

            const uint allSections = (1u << TerrainColumn.SlicesCount) - 1;
            uint retained = column.RequestedSectionMask & allSections;
            uint outgoing = allSections & ~retained;
            if ((column.DirtySectionMask & outgoing) != 0) {
                // 首次暂存前整列都在内存。保存接口依靠驻留掩码筛选脏分段。
                uint previousResident = column.ResidentSectionMask;
                column.ResidentSectionMask = allSections;
                try {
                    m_subsystemTerrain.TerrainSerializer.SaveResidentSections(column, outgoing);
                }
                finally {
                    column.ResidentSectionMask = previousResident;
                }
            }

            VoxelSectionArchive parked = new(column.Coords, 0, TerrainColumn.SlicesCount);
            if (outgoing != 0) {
                m_parkedSectionScratch ??= new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight];
                for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                    if ((outgoing & (1u << sectionY)) != 0) {
                        parked.Park(sectionY, column.GetStoredVoxelChunk(sectionY), m_parkedSectionScratch);
                    }
                }
            }

            // 先发布完整暂存记录和驻留范围，再移除暂存分段的实时引用。
            column.ParkedSections = parked;
            column.ResidentSectionMask = retained;
            column.UsesLocalSectionStreaming = true;
            for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
                if ((outgoing & (1u << sectionY)) != 0) {
                    column.ClearGeneratedSection(sectionY);
                }
            }
        }
    }
}
