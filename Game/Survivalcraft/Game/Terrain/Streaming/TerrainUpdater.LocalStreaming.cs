using Engine;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    byte[] m_parkedSectionScratch;

    public bool IsLocalSectionLoaded(Point3 coordinates) =>
        Terrain.WorldHeight.IntersectsChunk(coordinates.Y)
        && m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column
        && column.ThreadState >= TerrainColumnState.InvalidVertices1
        && (GetResidentSectionMask(column) & (1u << coordinates.Y)) != 0;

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
                column.UsesLocalSectionStreaming = true;
            }

            uint requested = column.RequestedSectionMask;
            uint incoming = requested & ~column.ResidentSectionMask;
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

    static void SetLocalSection(TerrainColumn column, int sectionY, VoxelChunk section) {
        if (section == null) {
            column.ClearGeneratedSection(sectionY);
        }
        else {
            column.WriteGeneratedSection(section);
        }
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

    void RestoreColumnEdits(TerrainColumn column) {
        TerrainStore serializer = m_subsystemTerrain.TerrainSerializer;
        if (!serializer.TryLoadColumnMetadata(column)) {
            return;
        }
        for (int sectionY = 0; sectionY < TerrainColumn.SlicesCount; sectionY++) {
            Point3 coordinates = new(column.Coords.X, sectionY, column.Coords.Y);
            if (serializer.TryLoadSection(coordinates, out VoxelChunk section)) {
                SetLocalSection(column, sectionY, section);
                column.RestoredSectionMask |= 1u << sectionY;
            }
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

    static uint GetResidentSectionMask(TerrainColumn column) {
        if (NetworkManager.IsClientRunning) {
            return column.NetworkSectionMask;
        }
        return column.UsesLocalSectionStreaming ? column.ResidentSectionMask : (1u << TerrainColumn.SlicesCount) - 1;
    }
}
