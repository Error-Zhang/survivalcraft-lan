using Engine;

namespace Game;

public partial class TerrainUpdater {
    SchedulingLocation[] m_schedulingLocations = [];
    int m_schedulingLocationCount;
    SchedulingLocation[] m_activeSchedulingLocations = [];
    int m_activeSchedulingLocationCount;
    ColumnPriority[] m_columnPriorities = [];
    int m_columnPriorityCount;
    bool m_advancingRequestedColumn;

    void UpdateRequestedChunkSingleStep(TerrainColumn column, int skylightValue) {
        bool previous = m_advancingRequestedColumn;
        m_advancingRequestedColumn = true;
        try {
            UpdateChunkSingleStep(column, skylightValue);
        }
        finally {
            m_advancingRequestedColumn = previous;
        }
    }

    readonly record struct SchedulingLocation(Vector2 Center, float VisibilityDistanceSquared, float ContentDistanceSquared,
        bool HasContent, bool HasGeometry) {
        public SchedulingLocation(in UpdateLocation location)
            : this(location.Center, MathUtils.Sqr(location.VisibilityDistance), MathUtils.Sqr(location.ContentDistance),
                GetContentSectionMask(location.Position.Y, location.ContentDistance) != 0,
                GetVisibleSectionMask(location.Position.Y, location.VisibilityDistance) != 0) { }
    }

    readonly record struct ColumnPriority(TerrainColumn Column, float ContentDistanceSquared, TerrainColumnState ContentTarget,
        float VisibilityDistanceSquared);

    internal TerrainColumn ScheduleTerrainUpdate(out TerrainColumnState desiredState) {
        double startedAt = Time.RealTime;
        TerrainColumn nearest = null;
        desiredState = TerrainColumnState.NotLoaded;
        float nearestDistanceSquared = float.MaxValue;
        lock (m_updateParametersLock) {
            m_threadUpdateParameters = m_updateParameters;
            TerrainColumn[] columns = m_threadUpdateParameters.Chunks;
            PrepareColumnPriorities(columns.Length, m_threadUpdateParameters.Locations);
            bool client = NetworkManager.IsClientRunning;
            for (int index = 0; index < columns.Length; index++) {
                TerrainColumn column = columns[index];
                ExchangeThreadColumnState(column);
                TerrainColumnState state = column.ThreadState;
                ref ColumnPriority priority = ref m_columnPriorities[index];
                if (state >= TerrainColumnState.Valid || (client && state == TerrainColumnState.NotLoaded)) {
                    if (priority.Column != null && !ReferenceEquals(priority.Column, column)) {
                        priority = default;
                    }
                    continue;
                }

                if (!ReferenceEquals(priority.Column, column)) {
                    priority = MeasureColumnPriority(column);
                }

                bool needsContent = state < TerrainColumnState.InvalidVertices1;
                float distanceSquared = needsContent ? priority.ContentDistanceSquared : priority.VisibilityDistanceSquared;
                if (distanceSquared < nearestDistanceSquared) {
                    nearestDistanceSquared = distanceSquared;
                    nearest = column;
                    desiredState = needsContent ? priority.ContentTarget : TerrainColumnState.Valid;
                }
            }
        }
        m_statistics.FindBestChunkTime += Time.RealTime - startedAt;
        m_statistics.FindBestChunkCount++;
        return nearest;
    }

    void PrepareColumnPriorities(int columnCount, Dictionary<int, UpdateLocation> locations) {
        if (m_columnPriorities.Length < columnCount) {
            Array.Resize(ref m_columnPriorities, Math.Max(columnCount, m_columnPriorities.Length * 2));
        }
        if (columnCount < m_columnPriorityCount) {
            m_columnPriorities.AsSpan(columnCount, m_columnPriorityCount - columnCount).Clear();
        }
        m_columnPriorityCount = columnCount;

        // 位置字典也允许原地更新。按枚举顺序比较，保留等距时原来的选择。
        int locationIndex = 0;
        if (m_schedulingLocationCount == locations.Count) {
            foreach (UpdateLocation location in locations.Values) {
                if (m_schedulingLocations[locationIndex] != new SchedulingLocation(in location)) {
                    break;
                }
                locationIndex++;
            }
            if (locationIndex == locations.Count) {
                return;
            }
        }

        if (m_schedulingLocations.Length < locations.Count) {
            Array.Resize(ref m_schedulingLocations, Math.Max(locations.Count, m_schedulingLocations.Length * 2));
        }
        m_schedulingLocationCount = locations.Count;
        locationIndex = 0;
        foreach (UpdateLocation location in locations.Values) {
            m_schedulingLocations[locationIndex++] = new SchedulingLocation(in location);
        }
        m_columnPriorities.AsSpan(0, columnCount).Clear();
    }

    ColumnPriority MeasureColumnPriority(TerrainColumn column) {
        float contentDistanceSquared = float.MaxValue;
        TerrainColumnState contentTarget = TerrainColumnState.NotLoaded;
        float visibilityDistanceSquared = float.MaxValue;
        foreach (ref readonly SchedulingLocation location in m_schedulingLocations.AsSpan(0, m_schedulingLocationCount)) {
            if (!location.HasContent) {
                continue;
            }
            float distanceSquared = Vector2.DistanceSquared(location.Center, column.Center);
            bool visible = location.HasGeometry && distanceSquared <= location.VisibilityDistanceSquared;
            if (visible && distanceSquared < visibilityDistanceSquared) {
                visibilityDistanceSquared = distanceSquared;
            }
            if (distanceSquared < contentDistanceSquared && (visible || distanceSquared <= location.ContentDistanceSquared)) {
                contentDistanceSquared = distanceSquared;
                contentTarget = visible ? TerrainColumnState.Valid : TerrainColumnState.InvalidVertices1;
            }
        }
        return new ColumnPriority(column, contentDistanceSquared, contentTarget, visibilityDistanceSquared);
    }

    static void ExchangeThreadColumnState(TerrainColumn column) {
        if (column.DowngradedState.HasValue) {
            column.ThreadState = column.DowngradedState.Value;
            column.DowngradedState = null;
        }
        else if (column.WasUpgraded) {
            column.UpgradedState = column.ThreadState;
        }
        column.WasUpgraded = false;
    }
}
