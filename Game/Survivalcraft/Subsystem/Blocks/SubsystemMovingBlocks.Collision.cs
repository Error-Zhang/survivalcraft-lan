using Engine;
using Engine.Voxels;

namespace Game;

public partial class SubsystemMovingBlocks {
    public void MovingBlocksCollision(MovingBlockSet movingBlockSet) {
        BoundingBox bounds = movingBlockSet.BoundingBox(extendToFillCells: true);
        foreach (MovingBlockSet other in m_movingBlockSets) {
            if (other != movingBlockSet && !other.Stop && ExclusiveBoxIntersection(bounds, other.BoundingBox(extendToFillCells: true))) {
                movingBlockSet.Stop = true;
                return;
            }
        }
    }

    public void TerrainCollision(MovingBlockSet movingBlockSet) {
        if (CollidedWithTerrain == null) {
            return;
        }

        Box box = movingBlockSet.Box;
        Vector3 position = movingBlockSet.Position;
        const long horizontalEnd = (long)int.MaxValue + 1;
        if (!TryGetCollisionCellRange(position.X, box.Left, (long)box.Left + box.Width, int.MinValue, horizontalEnd, out long firstX, out long endX)
            || !TryGetCollisionCellRange(position.Y, box.Top, (long)box.Top + box.Height, 0, TerrainColumn.Height, out long firstY, out long endY)
            || !TryGetCollisionCellRange(position.Z, box.Near, (long)box.Near + box.Depth, int.MinValue, horizontalEnd, out long firstZ, out long endZ)) {
            return;
        }

        Terrain terrain = m_subsystemTerrain.Terrain;
        bool useColumnStorage = terrain.GetType() == typeof(Terrain);
        Registration registration = new(movingBlockSet, movingBlockSet.RegistrationSequence);
        bool wasRegistered = IsCurrent(registration);
        for (long x = firstX; x < endX; x++) {
            for (long z = firstZ; z < endZ; z++) {
                int y = (int)firstY;
                while (TryFindNextCollision(terrain, (int)x, (int)z, y, (int)endY, useColumnStorage, out int hitY)) {
                    Point3 cell = new((int)x, hitY, (int)z);
                    foreach (Action<IMovingBlockSet, Point3> handler in Delegate.EnumerateInvocationList(CollidedWithTerrain)) {
                        handler(movingBlockSet, cell);
                        if (wasRegistered && !IsCurrent(registration)) {
                            return;
                        }
                    }
                    // 回调可能修改同一竖列。下一次查找从最新的驻留数据继续。
                    y = hitY + 1;
                }
            }
        }
    }

    static bool TryGetCollisionCellRange(float origin, long lower, long upper, long worldFirst, long worldEnd,
        out long first, out long end) {
        first = end = 0;
        if (!float.IsFinite(origin) || lower >= upper) {
            return false;
        }
        first = (long)Math.Clamp(Math.Floor((double)origin + lower), worldFirst, worldEnd);
        end = (long)Math.Clamp(Math.Ceiling((double)origin + upper), worldFirst, worldEnd);
        return first < end;
    }

    static bool TryFindNextCollision(Terrain terrain, int x, int z, int firstY, int endY, bool useColumnStorage, out int hitY) {
        hitY = 0;
        if (firstY >= endY) {
            return false;
        }
        if (!useColumnStorage) {
            for (int y = firstY; y < endY; y++) {
                if (Terrain.ExtractContents(terrain.GetCellValue(x, y, z)) != BuiltInBlocks.Air) {
                    hitY = y;
                    return true;
                }
            }
            return false;
        }
        if (terrain.GetColumnAtCell(x, z) is not TerrainColumn column) {
            return false;
        }

        lock (column.SectionMutationLock) {
            uint resident = TerrainUpdater.GetCollisionSectionMask(column);
            int localX = x & TerrainColumn.SizeMinusOne;
            int localZ = z & TerrainColumn.SizeMinusOne;
            for (int y = firstY; y < endY;) {
                int sectionY = y >> VoxelChunk.SizeBits;
                int sectionEnd = Math.Min(endY, (sectionY + 1) << VoxelChunk.SizeBits);
                if ((resident & (1u << sectionY)) == 0 || column.GetStoredVoxelChunk(sectionY) is not VoxelChunk section) {
                    y = sectionEnd;
                    continue;
                }
                if (section.TryGetUniformValue(out VoxelValue uniform)) {
                    if (uniform.BlockId != BuiltInBlocks.Air) {
                        hitY = y;
                        return true;
                    }
                    y = sectionEnd;
                    continue;
                }
                for (; y < sectionEnd; y++) {
                    if (section.GetCell(localX, y & TerrainColumn.SizeMinusOne, localZ).BlockId != BuiltInBlocks.Air) {
                        hitY = y;
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
