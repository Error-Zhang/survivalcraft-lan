using Engine;
using Engine.Voxels;

namespace Game;

public abstract partial class SubsystemFluidBlockBehavior {
    readonly List<Point3> m_fluidUpdates = [];
    readonly List<KeyValuePair<Point3, long>> m_fluidWrites = [];
    bool m_spreadingFluid;

    public void SpreadFluid() {
        if (m_spreadingFluid) {
            return;
        }
        m_spreadingFluid = true;
        try {
            PruneFluidWaiters();
            for (int pass = 0; pass < 2; pass++) {
                m_fluidUpdates.AddRange(m_toUpdate.Keys);
                m_toUpdate.Clear();
                foreach (Point3 cell in m_fluidUpdates) {
                    ScheduleFluidCell(cell);
                }
                m_fluidUpdates.Clear();

                m_fluidWrites.AddRange(m_toSet);
                m_toSet.Clear();
                foreach ((Point3 cell, long value) in m_fluidWrites) {
                    if (!TryReadSimulationCell(cell, out long current)) {
                        continue;
                    }
                    FluidBlock fluid = Registry.FluidBlocks[Terrain.ExtractContents(current)];
                    if (fluid != null && !fluid.IsTheSameFluid(Terrain.ExtractContents(value))) {
                        SubsystemTerrain.DestroyCell(0, cell.X, cell.Y, cell.Z, value, false, false);
                    }
                    else {
                        SubsystemTerrain.ChangeCell(cell.X, cell.Y, cell.Z, value);
                    }
                }
                m_fluidWrites.Clear();
                SubsystemTerrain.ProcessModifiedCells();
            }
        }
        finally {
            m_fluidUpdates.Clear();
            m_fluidWrites.Clear();
            m_spreadingFluid = false;
        }
    }

    void ScheduleFluidCell(Point3 cell) {
        ForgetFluidWaiter(cell);
        bool refreshTop = m_fluidTopsToRefresh.Remove(cell);
        if (!SubsystemTerrain.Terrain.IsCellValid(cell) || !TryReadSimulationCell(cell, out long current)) {
            return;
        }
        int contents = Terrain.ExtractContents(current);
        if (!m_fluidBlock.IsTheSameFluid(contents)) {
            return;
        }
        if (refreshTop) {
            UpdateIsTop(current, cell.X, cell.Y, cell.Z);
        }

        Point3 below = new(cell.X, cell.Y - 1, cell.Z);
        if (!TryReadSimulationCell(below, out long belowValue)) {
            WaitForFluidSection(cell, VoxelChunk.GetChunkCoordinates(below));
            return;
        }

        int maxLevel = m_fluidBlock.MaxLevel;
        int data = Terrain.ExtractData(current);
        int level = FluidBlock.GetLevel(data);
        if (level != 0) {
            int strongestNeighbor = maxLevel + 1;
            int sources = 0;
            for (int direction = 0; direction < 4; direction++) {
                if (!TryGetFluidNeighbor(cell, direction, out Point3 neighbor)) {
                    continue;
                }
                if (!TryReadSimulationCell(neighbor, out long neighborValue)) {
                    WaitForFluidSection(cell, VoxelChunk.GetChunkCoordinates(neighbor));
                    return;
                }
                if (m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(neighborValue))) {
                    int neighborLevel = FluidBlock.GetLevel(Terrain.ExtractData(neighborValue));
                    strongestNeighbor = Math.Min(strongestNeighbor, neighborLevel);
                    if (neighborLevel == 0) {
                        sources++;
                    }
                }
            }

            if (level <= strongestNeighbor) {
                Point3 above = new(cell.X, cell.Y + 1, cell.Z);
                if (!TryReadSimulationCell(above, out long aboveValue)) {
                    WaitForFluidSection(cell, VoxelChunk.GetChunkCoordinates(above));
                    return;
                }
                if (!m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(aboveValue))) {
                    int remaining = strongestNeighbor + 1;
                    long value = remaining <= maxLevel
                        ? Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, remaining))
                        : 0;
                    Set(cell.X, cell.Y, cell.Z, value);
                    return;
                }
            }

            if (m_generateSources && sources >= 2) {
                Set(cell.X, cell.Y, cell.Z, Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, 0)));
                return;
            }
        }

        int belowContents = Terrain.ExtractContents(belowValue);
        if (m_fluidBlock.IsTheSameFluid(belowContents)) {
            int belowData = Terrain.ExtractData(belowValue);
            if (FluidBlock.GetLevel(belowData) > 1) {
                Set(below.X, below.Y, below.Z, Terrain.MakeBlockValue(belowContents, 0, FluidBlock.SetLevel(belowData, 1)));
            }
            return;
        }

        long falling = Terrain.MakeBlockValue(m_fluidBlock.BlockIndex, 0, FluidBlock.SetLevel(0, 1));
        if (below.Y >= 0 && OnFluidInteract(belowValue, below.X, below.Y, below.Z, falling)) {
            return;
        }
        if (level < maxLevel) {
            ScheduleSidewaysFlow(cell, level + 1);
        }
    }

    void ScheduleSidewaysFlow(Point3 cell, int level) {
        ReadOnlySpan<int> order = [1, 0, 3, 2];
        Span<int> routeLevels = stackalloc int[4];
        int nearest = int.MaxValue;
        Point3? missing = null;
        m_visited.Clear();
        foreach (int direction in order) {
            int distance = TryGetFluidNeighbor(cell, direction, out Point3 neighbor)
                ? FindLevelAtNearestFall(neighbor, level, m_visited, ref missing)
                : int.MaxValue;
            routeLevels[direction] = distance;
            nearest = Math.Min(nearest, distance);
        }
        if (missing is Point3 dependency) {
            WaitForFluidSection(cell, dependency);
            return;
        }

        foreach (int direction in order) {
            if (routeLevels[direction] != nearest) {
                continue;
            }
            TryFlowToNeighbor(cell, direction, level);
            int crossDirection = direction < 2 ? 2 : 0;
            TryFlowToNeighbor(cell, crossDirection, m_fluidBlock.MaxLevel);
            TryFlowToNeighbor(cell, crossDirection + 1, m_fluidBlock.MaxLevel);
        }
    }

    void TryFlowToNeighbor(Point3 cell, int direction, int level) {
        if (TryGetFluidNeighbor(cell, direction, out Point3 neighbor)) {
            FlowTo(neighbor.X, neighbor.Y, neighbor.Z, level);
        }
    }

    public void Set(int x, int y, int z, long value) =>
        m_toSet.TryAdd(new Point3(x, y, z), value);

    public void FlowTo(int x, int y, int z, int level) {
        Point3 cell = new(x, y, z);
        if (level > m_fluidBlock.MaxLevel || !TryReadSimulationCell(cell, out long current)) {
            return;
        }
        int contents = Terrain.ExtractContents(current);
        if (m_fluidBlock.IsTheSameFluid(contents)) {
            int data = Terrain.ExtractData(current);
            if (level < FluidBlock.GetLevel(data)) {
                Set(x, y, z, Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, level)));
            }
        }
        else {
            OnFluidInteract(current, x, y, z, Terrain.MakeBlockValue(m_fluidBlock.BlockIndex, 0, FluidBlock.SetLevel(0, level)));
        }
    }

    public int LevelAtNearestFall(int x, int y, int z, int level, Dictionary<Point3, int> levels) {
        Point3? missing = null;
        return FindLevelAtNearestFall(new Point3(x, y, z), level, levels, ref missing);
    }

    int FindLevelAtNearestFall(Point3 cell, int level, Dictionary<Point3, int> levels, ref Point3? missing) {
        if (level > m_fluidBlock.MaxLevel || levels.TryGetValue(cell, out int visitedLevel) && level >= visitedLevel) {
            return int.MaxValue;
        }
        levels[cell] = level;
        if (!TryReadSimulationCell(cell, out long current)) {
            missing ??= VoxelChunk.GetChunkCoordinates(cell);
            return int.MaxValue;
        }

        int contents = Terrain.ExtractContents(current);
        if (m_fluidBlock.IsTheSameFluid(contents)
            ? FluidBlock.GetLevel(Terrain.ExtractData(current)) < level
            : Registry.Blocks[contents].IsFluidBlocker_(current)) {
            return int.MaxValue;
        }

        if (cell.Y > 0) {
            Point3 below = new(cell.X, cell.Y - 1, cell.Z);
            if (!TryReadSimulationCell(below, out long belowValue)) {
                missing ??= VoxelChunk.GetChunkCoordinates(below);
                return int.MaxValue;
            }
            int belowContents = Terrain.ExtractContents(belowValue);
            if (m_fluidBlock.IsTheSameFluid(belowContents) || !Registry.Blocks[belowContents].IsFluidBlocker_(belowValue)) {
                return level;
            }
        }
        int nearest = int.MaxValue;
        for (int direction = 0; direction < 4; direction++) {
            if (TryGetFluidNeighbor(cell, direction, out Point3 neighbor)) {
                nearest = Math.Min(nearest, FindLevelAtNearestFall(neighbor, level + 1, levels, ref missing));
            }
        }
        return nearest;
    }

    static bool TryGetFluidNeighbor(Point3 cell, int direction, out Point3 neighbor) {
        Point2 offset = m_sideNeighbors[direction];
        long x = (long)cell.X + offset.X;
        long z = (long)cell.Z + offset.Y;
        if (x is < int.MinValue or > int.MaxValue || z is < int.MinValue or > int.MaxValue) {
            neighbor = default;
            return false;
        }
        neighbor = new Point3((int)x, cell.Y, (int)z);
        return true;
    }

    bool TryReadSimulationCell(Point3 cell, out long value) {
        if (SubsystemTerrain.TerrainUpdater is TerrainUpdater updater) {
            return updater.TryGetResidentCell(cell, out value);
        }
        value = SubsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
        return true;
    }
}
