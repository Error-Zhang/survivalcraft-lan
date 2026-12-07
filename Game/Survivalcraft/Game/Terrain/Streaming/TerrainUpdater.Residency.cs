using Engine;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    public bool IsLocalSectionLoaded(Point3 coordinates) =>
        Terrain.WorldHeight.IntersectsChunk(coordinates.Y)
        && m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column
        && column.ThreadState >= TerrainColumnState.InvalidVertices1
        && (GetResidentSectionMask(column) & (1u << coordinates.Y)) != 0;

    public bool IsNetworkSectionLoaded(Point3 coordinates) =>
        Terrain.WorldHeight.IntersectsChunk(coordinates.Y)
        && m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column
        && (column.NetworkSectionMask & (1u << coordinates.Y)) != 0;

    internal bool IsCollisionSectionLoaded(Point3 coordinates) =>
        Terrain.WorldHeight.IntersectsChunk(coordinates.Y)
        && m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column
        && (GetCollisionSectionMask(column) & (1u << coordinates.Y)) != 0;

    public bool AreCollisionSectionsLoaded(BoundingBox bounds) {
        if (!Terrain.WorldHeight.TryGetChunkBounds(Terrain.ToCell(bounds.Min), Terrain.ToCell(bounds.Max), out Point3 min, out Point3 max)) {
            return true;
        }
        uint expected = (uint.MaxValue >> (31 - (max.Y - min.Y))) << min.Y;
        for (int x = min.X; x <= max.X; x++) {
            for (int z = min.Z; z <= max.Z; z++) {
                TerrainColumn column = m_terrain.GetColumnAtCoords(x, z);
                if (column == null || (GetCollisionSectionMask(column) & expected) != expected) {
                    return false;
                }
            }
        }
        return true;
    }

    // 世界边界外是空气，缺少驻留分段时由调用方推迟操作。
    internal bool TryGetResidentCell(Point3 cell, out long value) {
        value = 0;
        if (!m_terrain.IsCellValid(cell)) {
            return true;
        }
        if (m_terrain.GetColumnAtCell(cell.X, cell.Z) is not TerrainColumn column) {
            return false;
        }

        lock (column.SectionMutationLock) {
            uint sectionBit = 1u << (cell.Y >> VoxelChunk.SizeBits);
            if ((GetCollisionSectionMask(column) & sectionBit) == 0) {
                return false;
            }

            value = column.GetCellValueFast(cell.X & TerrainColumn.SizeMinusOne, cell.Y, cell.Z & TerrainColumn.SizeMinusOne);
            return true;
        }
    }

    internal static uint GetCollisionSectionMask(TerrainColumn column) {
        if (!NetworkManager.IsClientRunning && !column.UsesLocalSectionStreaming && column.State < TerrainColumnState.InvalidLight) {
            return 0;
        }
        return GetResidentSectionMask(column);
    }

    static uint GetResidentSectionMask(TerrainColumn column) {
        if (NetworkManager.IsClientRunning) {
            return column.NetworkSectionMask;
        }
        return column.UsesLocalSectionStreaming ? column.ResidentSectionMask : (1u << TerrainColumn.SlicesCount) - 1;
    }
}
