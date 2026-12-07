using Engine;
using Engine.Voxels;

namespace Game;

internal static class TerrainLightSampler {
    public static bool TryReadShaft(Terrain terrain, Point3 cell, int upperY, out int lower, out int? upper) {
        lower = 0;
        upper = null;
        if (!Terrain.WorldHeight.ContainsCell(cell.Y) || terrain.GetColumnAtCell(cell.X, cell.Z) is not TerrainColumn column) {
            return false;
        }

        lock (column.SectionMutationLock) {
            uint resident = GetReadySections(column);
            if (!ContainsSection(resident, cell.Y)) {
                return false;
            }

            int x = cell.X & TerrainColumn.SizeMinusOne;
            int z = cell.Z & TerrainColumn.SizeMinusOne;
            lower = column.GetCellLightFast(x, cell.Y, z);
            if (upperY == cell.Y) {
                upper = lower;
            }
            else if (Terrain.WorldHeight.ContainsCell(upperY) && ContainsSection(resident, upperY)) {
                upper = column.GetCellLightFast(x, upperY, z);
            }
            return true;
        }
    }

    // 相邻角点按照所在的地形列分组，每列在同一次锁内采样。
    internal static bool TryReadGrid(Terrain terrain, Point3 min, Point3 max, Span<(int Lower, int Upper)> samples) {
        bool splitX = (min.X >> TerrainColumn.SizeBits) != (max.X >> TerrainColumn.SizeBits);
        bool splitZ = (min.Z >> TerrainColumn.SizeBits) != (max.Z >> TerrainColumn.SizeBits);
        int leftX = splitX ? min.X : max.X;
        int nearZ = splitZ ? min.Z : max.Z;
        if (!TryReadColumn(terrain, min, new Point3(leftX, max.Y, nearZ), samples)) {
            return false;
        }
        if (splitX && !TryReadColumn(terrain, new Point3(max.X, min.Y, min.Z), new Point3(max.X, max.Y, nearZ), samples[1..])) {
            return false;
        }
        if (splitZ && !TryReadColumn(terrain, new Point3(min.X, min.Y, max.Z), new Point3(leftX, max.Y, max.Z), samples[2..])) {
            return false;
        }
        if (splitX && splitZ && !TryReadColumn(terrain, new Point3(max.X, min.Y, max.Z), max, samples[3..])) {
            return false;
        }

        // Z 和 X 各自按低坐标到高坐标排列，重合的角点共用一次读取。
        if (min.X == max.X) {
            samples[1] = samples[0];
            if (min.Z != max.Z) {
                samples[3] = samples[2];
            }
        }
        if (min.Z == max.Z) {
            samples[2] = samples[0];
            samples[3] = samples[1];
        }
        return true;
    }

    static bool TryReadColumn(Terrain terrain, Point3 min, Point3 max, Span<(int Lower, int Upper)> samples) {
        if (terrain.GetColumnAtCell(min.X, min.Z) is not TerrainColumn column) {
            return false;
        }

        lock (column.SectionMutationLock) {
            uint resident = GetReadySections(column);
            if (!ContainsSection(resident, min.Y)) {
                return false;
            }
            // 未驻留的上层使用各自的下层值。驻留空分段仍返回零光。
            int upperY = ContainsSection(resident, max.Y) ? max.Y : min.Y;
            int x0 = min.X & TerrainColumn.SizeMinusOne;
            int z0 = min.Z & TerrainColumn.SizeMinusOne;
            int x1 = max.X & TerrainColumn.SizeMinusOne;
            int z1 = max.Z & TerrainColumn.SizeMinusOne;
            samples[0] = ReadShaft(column, x0, z0, min.Y, upperY);
            if (x0 != x1) {
                samples[1] = ReadShaft(column, x1, z0, min.Y, upperY);
            }
            if (z0 != z1) {
                samples[2] = ReadShaft(column, x0, z1, min.Y, upperY);
                if (x0 != x1) {
                    samples[3] = ReadShaft(column, x1, z1, min.Y, upperY);
                }
            }
            return true;
        }
    }

    static (int Lower, int Upper) ReadShaft(TerrainColumn column, int x, int z, int lowerY, int upperY) {
        int lower = column.GetCellLightFast(x, lowerY, z);
        return (lower, upperY == lowerY ? lower : column.GetCellLightFast(x, upperY, z));
    }

    static uint GetReadySections(TerrainColumn column) =>
        column.State >= TerrainColumnState.InvalidVertices1 && column.Shafts != null ? TerrainUpdater.GetCollisionSectionMask(column) : 0;

    static bool ContainsSection(uint sections, int y) => (sections & (1u << (y >> VoxelChunk.SizeBits))) != 0;
}