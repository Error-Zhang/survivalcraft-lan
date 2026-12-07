using Engine;
using Engine.Voxels;

namespace Game;

public readonly record struct TerrainShaftChange(Point2 Column, byte Index, int Value);

public partial class TerrainUpdater {
    const int MaximumVerticalContentDistance = MaximumVerticalGeometryDistance + VoxelChunk.Size;
    const int NetworkSectionsPerPlayer = 48;

    sealed class PlayerSectionSync {
        public PriorityQueue<Point3, float> Pending { get; } = new();
        public HashSet<Point3> Sent { get; } = [];
    }

    readonly Dictionary<int, PlayerSectionSync> m_playerSectionSync = [];
    readonly Dictionary<TerrainColumn, HashSet<byte>> m_networkShaftChanges = new(ReferenceEqualityComparer.Instance);

    static float GetVerticalContentDistance(float distance) =>
        Math.Clamp(distance + VoxelChunk.Size, 2 * VoxelChunk.Size, MaximumVerticalContentDistance);

    static uint GetRequestedSectionMask(Vector3 position, float distance, float verticalDistance) {
        VoxelStreamingWindow window = new(position, distance, verticalDistance);
        window.GetVerticalBounds(Terrain.WorldHeight, out int first, out int last);
        uint mask = 0;
        for (int section = first; section <= last; section++) {
            mask |= 1u << section;
        }
        return mask;
    }

    public void SetPlayerChunkSyncLocation(int playerIndex, Vector3 position, float contentDistance) {
        if (contentDistance <= 0f) {
            RemovePlayerChunkSendState(playerIndex);
            return;
        }

        float verticalDistance = GetVerticalContentDistance(contentDistance);
        VoxelStreamingWindow window = new(position, contentDistance, verticalDistance);
        if (!m_playerSectionSync.TryGetValue(playerIndex, out PlayerSectionSync sync)) {
            sync = new PlayerSectionSync();
            m_playerSectionSync.Add(playerIndex, sync);
        }

        sync.Pending.Clear();
        sync.Sent.RemoveWhere(coordinates => !window.Contains(coordinates));
        foreach (Point3 coordinates in window.EnumerateChunks(Terrain.WorldHeight, includeContainingColumn: false)) {
            if (!sync.Sent.Contains(coordinates)) {
                Vector3 center = ((Vector3)coordinates + new Vector3(0.5f)) * VoxelChunk.Size;
                sync.Pending.Enqueue(coordinates, Vector3.DistanceSquared(position, center));
            }
        }
    }

    public void RemovePlayerChunkSendState(int playerIndex) => m_playerSectionSync.Remove(playerIndex);

    public void MarkNetworkSectionsSent(int playerIndex, IEnumerable<Point3> coordinates) {
        if (m_playerSectionSync.TryGetValue(playerIndex, out PlayerSectionSync sync)) {
            sync.Sent.UnionWith(coordinates);
        }
    }

    public (bool Pending, bool Sent) GetPlayerSectionSyncStatus(int playerIndex, Point3 coordinates) =>
        m_playerSectionSync.TryGetValue(playerIndex, out PlayerSectionSync sync)
            ? (sync.Pending.UnorderedItems.Any(item => item.Element == coordinates), sync.Sent.Contains(coordinates))
            : default;

    void SendRequestedNetworkSections() {
        if (m_playerSectionSync.Count == 0 || !Time.PeriodicEvent(0.1, 0.0)) {
            return;
        }

        SendNetworkShaftChanges();
        Span<(Point3 Coordinates, float Priority)> deferred = stackalloc (Point3, float)[NetworkSectionsPerPlayer];
        foreach ((int playerIndex, PlayerSectionSync sync) in m_playerSectionSync) {
            int count = Math.Min(sync.Pending.Count, NetworkSectionsPerPlayer);
            if (count == 0) {
                continue;
            }
            List<(Point3 Coordinates, float Priority)> ready = null;
            int deferredCount = 0;
            for (int index = 0; index < count; index++) {
                sync.Pending.TryDequeue(out Point3 coordinates, out float priority);
                TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z);
                if (column?.ThreadState >= TerrainColumnState.InvalidVertices1) {
                    (ready ??= []).Add((coordinates, priority));
                }
                else {
                    deferred[deferredCount++] = (coordinates, priority);
                }
            }
            for (int index = 0; index < deferredCount; index++) {
                var item = deferred[index];
                sync.Pending.Enqueue(item.Coordinates, item.Priority);
            }
            if (ready != null) {
                Point3[] coordinates = new Point3[ready.Count];
                for (int index = 0; index < ready.Count; index++) {
                    coordinates[index] = ready[index].Coordinates;
                }
                ModsManager.HookAction("OnNetworkTerrainSyncSections", loader =>
                    loader.OnNetworkTerrainSyncSections(this, playerIndex, coordinates));
                foreach (var request in ready) {
                    if (!sync.Sent.Contains(request.Coordinates)) {
                        sync.Pending.Enqueue(request.Coordinates, request.Priority);
                    }
                }
            }
        }
    }

    public bool TryCreateNetworkSectionSnapshot(Point3 coordinates, out VoxelChunk section, Span<int> shafts) {
        section = null;
        if (!Terrain.WorldHeight.IntersectsChunk(coordinates.Y) || shafts.Length != TerrainColumn.Size * TerrainColumn.Size) {
            return false;
        }
        m_updateEvent.WaitOne();
        try {
            TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z);
            if (column == null || column.ThreadState < TerrainColumnState.InvalidVertices1
                || (GetResidentSectionMask(column) & (1u << coordinates.Y)) == 0) {
                return false;
            }
            column.ShaftValues.CopyTo(shafts);
            section = column.GetStoredVoxelChunk(coordinates.Y)?.CreateSnapshot() ?? new VoxelChunk(coordinates);
            column.TracksNetworkShaftChanges = true;
            return true;
        }
        finally {
            m_updateEvent.Set();
        }
    }

    public bool TryApplyNetworkSection(VoxelChunk section, ReadOnlySpan<int> shafts) {
        Point3 coordinates = section.Coordinates;
        if (!Terrain.WorldHeight.IntersectsChunk(coordinates.Y) || shafts.Length != TerrainColumn.Size * TerrainColumn.Size) {
            return false;
        }
        m_updateEvent.WaitOne();
        try {
            TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z);
            uint bit = 1u << coordinates.Y;
            if (column == null || (column.RequestedSectionMask & bit) == 0) {
                return false;
            }

            shafts.CopyTo(column.ShaftValues);
            column.WriteGeneratedSection(section);
            column.NetworkSectionMask |= bit;
            if ((column.NetworkSectionMask & column.RequestedSectionMask) == column.RequestedSectionMask) {
                column.IsLoaded = true;
                column.State = TerrainColumnState.InvalidVertices1;
                column.ThreadState = TerrainColumnState.InvalidVertices1;
                column.UpgradedState = null;
                column.DowngradedState = null;
                column.WasDowngraded = false;
                column.WasUpgraded = false;
                UnpauseUpdateThread();
            }
            return true;
        }
        finally {
            m_updateEvent.Set();
        }
    }

    void RecordNetworkShaftChange(TerrainColumn column, int x, int z) {
        // 光照线程持有更新令牌。同步更新与发送都在游戏线程执行。
        if (!m_networkShaftChanges.TryGetValue(column, out HashSet<byte> shafts)) {
            shafts = [];
            m_networkShaftChanges.Add(column, shafts);
        }
        shafts.Add((byte)(x + z * TerrainColumn.Size));
    }

    void SendNetworkShaftChanges() {
        if (!m_updateEvent.WaitOne(0)) {
            return;
        }

        Dictionary<Point2, TerrainShaftChange[]> ready = null;
        try {
            foreach ((TerrainColumn column, HashSet<byte> shafts) in m_networkShaftChanges) {
                if (column.ThreadState < TerrainColumnState.InvalidPropagatedLight || column.WasDowngraded
                    || column.DowngradedState.HasValue) {
                    continue;
                }

                TerrainShaftChange[] changes = new TerrainShaftChange[shafts.Count];
                int offset = 0;
                foreach (byte index in shafts) {
                    changes[offset++] = new TerrainShaftChange(column.Coords, index, column.Shafts[index]);
                }
                (ready ??= []).Add(column.Coords, changes);
                m_networkShaftChanges.Remove(column);
            }
        }
        finally {
            m_updateEvent.Set();
        }

        if (ready == null) {
            return;
        }
        foreach ((int playerIndex, PlayerSectionSync sync) in m_playerSectionSync) {
            List<TerrainShaftChange> updates = null;
            foreach ((Point2 column, TerrainShaftChange[] changes) in ready) {
                for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
                    if (sync.Sent.Contains(new Point3(column.X, section, column.Y))) {
                        (updates ??= []).AddRange(changes);
                        break;
                    }
                }
            }
            if (updates != null) {
                ModsManager.HookAction("OnNetworkTerrainSyncShafts", loader =>
                    loader.OnNetworkTerrainSyncShafts(this, playerIndex, updates));
            }
        }
    }

    public void ApplyNetworkShaftChanges(IReadOnlyList<TerrainShaftChange> changes) {
        m_updateEvent.WaitOne();
        try {
            foreach (TerrainShaftChange change in changes) {
                TerrainColumn column = m_terrain.GetColumnAtCoords(change.Column.X, change.Column.Y);
                if (column == null || column.NetworkSectionMask == 0 || column.Shafts[change.Index] == change.Value) {
                    continue;
                }
                column.Shafts[change.Index] = change.Value;
                if (column.IsLoaded && column.State > TerrainColumnState.InvalidLight) {
                    DowngradeChunkNeighborhoodState(column.Coords, 1, TerrainColumnState.InvalidLight, false);
                }
            }
        }
        finally {
            m_updateEvent.Set();
        }
    }

    public bool IsNetworkSectionLoaded(Point3 coordinates) =>
        Terrain.WorldHeight.IntersectsChunk(coordinates.Y)
        && m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column
        && (column.NetworkSectionMask & (1u << coordinates.Y)) != 0;

    public bool AreCollisionSectionsLoaded(BoundingBox bounds) {
        Point3 min = VoxelChunk.GetChunkCoordinates(Terrain.ToCell(bounds.Min));
        Point3 max = VoxelChunk.GetChunkCoordinates(Terrain.ToCell(bounds.Max));
        int firstY = Math.Max(min.Y, Terrain.WorldHeight.FirstChunkY);
        int lastY = Math.Min(max.Y, Terrain.WorldHeight.LastChunkY);
        if (lastY < firstY) {
            return true;
        }
        uint expected = ((1u << (lastY - firstY + 1)) - 1) << firstY;
        for (int x = min.X; x <= max.X; x++) {
            for (int z = min.Z; z <= max.Z; z++) {
                TerrainColumn column = m_terrain.GetColumnAtCoords(x, z);
                if (column == null || (GetResidentSectionMask(column) & expected) != expected) {
                    return false;
                }
            }
        }
        return true;
    }
}
