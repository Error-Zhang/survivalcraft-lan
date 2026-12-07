using Engine;
using Engine.Voxels;
using BitOperations = System.Numerics.BitOperations;

namespace Game;

public readonly record struct TerrainShaftChange(Point2 Column, byte Index, int Value);

// 空分段也有明确坐标，Voxels 为空表示已确认的全空气分段。
public readonly record struct TerrainNetworkSectionSnapshot(Point3 Coordinates, VoxelChunk Voxels, ReadOnlyMemory<int> Shafts);

public partial class TerrainUpdater {
    const int NetworkSectionsPerPlayer = 48;
    const int NetworkShaftCount = TerrainColumn.Size * TerrainColumn.Size;

    sealed class PlayerSectionSync {
        public Dictionary<Point3, float> Pending { get; } = [];
        public HashSet<Point3> Sent { get; } = [];
    }

    readonly Dictionary<int, PlayerSectionSync> m_playerSectionSync = [];
    PriorityQueue<Point3, float> m_readyNetworkSections;
    // 方块编辑和更新线程都可能登记。发布持有更新令牌，再获取此锁。
    readonly Lock m_networkShaftChangesLock = new();
    readonly Dictionary<TerrainColumn, HashSet<byte>> m_networkShaftChanges = new(ReferenceEqualityComparer.Instance);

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
                sync.Pending.Add(coordinates, Vector3.DistanceSquared(position, center));
            }
        }
    }

    public void RemovePlayerChunkSendState(int playerIndex) => m_playerSectionSync.Remove(playerIndex);

    public void MarkNetworkSectionsSent(int playerIndex, IEnumerable<Point3> coordinates) {
        if (m_playerSectionSync.TryGetValue(playerIndex, out PlayerSectionSync sync)) {
            foreach (Point3 coordinate in coordinates) {
                sync.Pending.Remove(coordinate);
                sync.Sent.Add(coordinate);
            }
        }
    }

    public (bool Pending, bool Sent) GetPlayerSectionSyncStatus(int playerIndex, Point3 coordinates) =>
        m_playerSectionSync.TryGetValue(playerIndex, out PlayerSectionSync sync)
            ? (sync.Pending.ContainsKey(coordinates), sync.Sent.Contains(coordinates))
            : default;

    void SendRequestedNetworkSections() {
        if (m_playerSectionSync.Count == 0 || !Time.PeriodicEvent(0.1, 0.0)) {
            return;
        }

        SendNetworkShaftChanges();
        DispatchRequestedNetworkSections();
    }

    internal void DispatchRequestedNetworkSections() {
        TerrainColumn[] columns = m_terrain.AllocatedColumns;
        foreach ((int playerIndex, PlayerSectionSync sync) in m_playerSectionSync) {
            if (sync.Pending.Count == 0) {
                continue;
            }
            // 只选择已就绪的请求。堆顶保留最远的候选，以便用更近的区段替换。
            var ready = m_readyNetworkSections ??= new(NetworkSectionsPerPlayer, Comparer<float>.Create(static (left, right) => right.CompareTo(left)));
            foreach (TerrainColumn column in columns) {
                if (column.ThreadState < TerrainColumnState.InvalidVertices1) {
                    continue;
                }
                uint sections = GetResidentSectionMask(column);
                while (sections != 0) {
                    int sectionY = BitOperations.TrailingZeroCount(sections);
                    sections &= sections - 1;
                    Point3 coordinates = new(column.Coords.X, sectionY, column.Coords.Y);
                    if (!sync.Pending.TryGetValue(coordinates, out float priority)) {
                        continue;
                    }
                    if (ready.Count < NetworkSectionsPerPlayer) {
                        ready.Enqueue(coordinates, priority);
                    }
                    else if (ready.TryPeek(out _, out float farthest) && priority < farthest) {
                        ready.DequeueEnqueue(coordinates, priority);
                    }
                }
            }
            if (ready.Count == 0) {
                continue;
            }
            Point3[] batch = new Point3[ready.Count];
            for (int index = batch.Length - 1; index >= 0; index--) {
                batch[index] = ready.Dequeue();
            }
            ModsManager.HookAction("OnNetworkTerrainSyncSections", loader =>
                loader.OnNetworkTerrainSyncSections(this, playerIndex, batch));
        }
    }

    public bool TryCreateNetworkSectionSnapshot(Point3 coordinates, out VoxelChunk section, Span<int> shafts) {
        section = null;
        if (!Terrain.WorldHeight.IntersectsChunk(coordinates.Y) || shafts.Length != NetworkShaftCount) {
            return false;
        }
        m_updateEvent.WaitOne();
        try {
            TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z);
            if (column == null) {
                return false;
            }
            lock (column.SectionMutationLock) {
                if ((GetReadyNetworkSections(column) & (1u << coordinates.Y)) == 0) {
                    return false;
                }
                column.ShaftValues.CopyTo(shafts);
                section = CaptureNetworkVoxels(column, coordinates.Y) ?? new VoxelChunk(coordinates);
                return true;
            }
        }
        finally {
            m_updateEvent.Set();
        }
    }

    public List<TerrainNetworkSectionSnapshot> CreateNetworkSectionSnapshots(ReadOnlySpan<Point3> coordinates) {
        List<TerrainNetworkSectionSnapshot> snapshots = new(coordinates.Length);
        if (coordinates.IsEmpty) {
            return snapshots;
        }

        m_updateEvent.WaitOne();
        try {
            for (int start = 0; start < coordinates.Length;) {
                Point3 first = coordinates[start];
                int end = start + 1;
                while (end < coordinates.Length && coordinates[end].X == first.X && coordinates[end].Z == first.Z) {
                    end++;
                }
                if (m_terrain.GetColumnAtCoords(first.X, first.Z) is TerrainColumn column) {
                    CaptureNetworkColumn(column, coordinates[start..end], snapshots);
                }
                start = end;
            }
        }
        finally {
            m_updateEvent.Set();
        }
        return snapshots;
    }

    static void CaptureNetworkColumn(TerrainColumn column, ReadOnlySpan<Point3> coordinates,
        List<TerrainNetworkSectionSnapshot> snapshots) {
        lock (column.SectionMutationLock) {
            uint readySections = GetReadyNetworkSections(column);
            if (readySections == 0) {
                return;
            }
            int[] shafts = null;
            foreach (Point3 section in coordinates) {
                if (!Terrain.WorldHeight.IntersectsChunk(section.Y) || (readySections & (1u << section.Y)) == 0) {
                    continue;
                }
                // 相邻同列请求共用一份只读元数据，体素和元数据都在列锁内复制。
                shafts ??= column.ShaftValues.ToArray();
                snapshots.Add(new TerrainNetworkSectionSnapshot(section, CaptureNetworkVoxels(column, section.Y), shafts));
            }
        }
    }

    static uint GetReadyNetworkSections(TerrainColumn column) =>
        column.ThreadState >= TerrainColumnState.InvalidVertices1 ? GetResidentSectionMask(column) : 0;

    static VoxelChunk CaptureNetworkVoxels(TerrainColumn column, int sectionY) {
        VoxelChunk section = column.GetStoredVoxelChunk(sectionY)?.CreateSnapshot();
        column.TracksNetworkShaftChanges = true;
        return section;
    }

    public bool TryApplyNetworkSection(VoxelChunk section, ReadOnlySpan<int> shafts) {
        Point3 coordinates = section.Coordinates;
        uint bit = GetNetworkSectionBit(coordinates.Y, shafts.Length);
        if (bit == 0) {
            return false;
        }

        bool unpause = false;
        m_updateEvent.WaitOne();
        try {
            TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z);
            if (column == null) {
                return false;
            }
            lock (column.SectionMutationLock) {
                if ((column.RequestedSectionMask & bit) == 0) {
                    return false;
                }
                column.WriteGeneratedSection(section);
                unpause = PublishNetworkSections(column, bit, shafts);
            }
            return true;
        }
        finally {
            m_updateEvent.Set();
            if (unpause) {
                UnpauseUpdateThread();
            }
        }
    }

    public void ApplyNetworkSections(ReadOnlySpan<TerrainNetworkSectionSnapshot> sections) {
        if (sections.IsEmpty) {
            return;
        }

        bool unpause = false;
        m_updateEvent.WaitOne();
        try {
            for (int start = 0; start < sections.Length;) {
                Point3 coordinates = sections[start].Coordinates;
                int end = start + 1;
                while (end < sections.Length && sections[end].Coordinates.X == coordinates.X
                    && sections[end].Coordinates.Z == coordinates.Z) {
                    end++;
                }
                if (m_terrain.GetColumnAtCoords(coordinates.X, coordinates.Z) is TerrainColumn column) {
                    ApplyNetworkColumn(column, sections[start..end], ref unpause);
                }
                start = end;
            }
        }
        finally {
            m_updateEvent.Set();
            if (unpause) {
                UnpauseUpdateThread();
            }
        }
    }

    static void ApplyNetworkColumn(TerrainColumn column, ReadOnlySpan<TerrainNetworkSectionSnapshot> sections, ref bool unpause) {
        lock (column.SectionMutationLock) {
            uint applied = 0;
            ReadOnlySpan<int> latestShafts = default;
            try {
                foreach (TerrainNetworkSectionSnapshot snapshot in sections) {
                    Point3 coordinates = snapshot.Coordinates;
                    uint bit = GetNetworkSectionBit(coordinates.Y, snapshot.Shafts.Length);
                    if ((column.RequestedSectionMask & bit) == 0
                        || (snapshot.Voxels != null && snapshot.Voxels.Coordinates != coordinates)) {
                        continue;
                    }
                    column.SetGeneratedSection(coordinates.Y, snapshot.Voxels);
                    applied |= bit;
                    latestShafts = snapshot.Shafts.Span;
                }
            }
            finally {
                if (applied != 0) {
                    // 维持包内顺序。相邻同列分段只复制最后一个有效快照的轴列数据。
                    unpause |= PublishNetworkSections(column, applied, latestShafts);
                }
            }
        }
    }

    static uint GetNetworkSectionBit(int sectionY, int shaftCount) =>
        shaftCount == NetworkShaftCount && Terrain.WorldHeight.IntersectsChunk(sectionY) ? 1u << sectionY : 0;

    static bool PublishNetworkSections(TerrainColumn column, uint applied, ReadOnlySpan<int> shafts) {
        shafts.CopyTo(column.ShaftValues);
        column.NetworkSectionMask |= applied;
        if ((column.NetworkSectionMask & column.RequestedSectionMask) != column.RequestedSectionMask) {
            return false;
        }

        column.IsLoaded = true;
        column.State = TerrainColumnState.InvalidVertices1;
        column.ThreadState = TerrainColumnState.InvalidVertices1;
        column.UpgradedState = null;
        column.DowngradedState = null;
        column.WasDowngraded = false;
        column.WasUpgraded = false;
        return true;
    }

    internal void RecordNetworkShaftChange(TerrainColumn column, int x, int z) {
        lock (m_networkShaftChangesLock) {
            if (!column.TracksNetworkShaftChanges) {
                return;
            }
            if (!m_networkShaftChanges.TryGetValue(column, out HashSet<byte> shafts)) {
                shafts = [];
                m_networkShaftChanges.Add(column, shafts);
            }
            shafts.Add((byte)(x + z * TerrainColumn.Size));
        }
    }

    void SendNetworkShaftChanges() {
        if (!m_updateEvent.WaitOne(0)) {
            return;
        }

        Dictionary<Point2, TerrainShaftChange[]> ready = null;
        try {
            lock (m_networkShaftChangesLock) {
                List<TerrainColumn> completed = null;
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
                    (completed ??= []).Add(column);
                }
                if (completed != null) {
                    foreach (TerrainColumn column in completed) {
                        m_networkShaftChanges.Remove(column);
                    }
                }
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
}
