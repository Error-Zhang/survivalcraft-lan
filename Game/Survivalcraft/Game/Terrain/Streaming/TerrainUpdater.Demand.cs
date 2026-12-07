using Engine;
using Engine.Voxels;

namespace Game {
    public partial class TerrainUpdater {
        public struct UpdateLocation {
            public Vector3 Position;

            public readonly Vector2 Center => Position.XZ;

            public Vector3? LastChunksUpdateCenter;

            public float VisibilityDistance;

            public float ContentDistance;
        }

        public const float m_updateHysteresis = 8f;

        const int MaximumVerticalGeometryDistance = 4 * VoxelChunk.Size;
        const int MaximumVerticalContentDistance = MaximumVerticalGeometryDistance + VoxelChunk.Size;

        public Dictionary<int, UpdateLocation?> m_pendingLocations = [];
        readonly HashSet<int> m_pendingNetworkLocations = [];

        public Dictionary<int, UpdateLocation> UpdateLocations => m_updateParameters.Locations;

        public void SetLastChunksUpdateCenter(int locationIndex, Vector3? v) {
            if (m_pendingLocations.TryGetValue(locationIndex, out UpdateLocation? pending)) {
                if (!pending.HasValue) {
                    return;
                }
            }
            else if (m_updateParameters.Locations.TryGetValue(locationIndex, out UpdateLocation committed)) {
                pending = committed;
            }
            else {
                return;
            }
            UpdateLocation value = pending.Value;
            value.LastChunksUpdateCenter = v;
            m_pendingLocations[locationIndex] = value;
        }

        public void SetUpdateLocation(int locationIndex, Vector3 position, float visibilityDistance, float contentDistance) {
            contentDistance = MathUtils.Max(contentDistance, visibilityDistance);
            m_updateParameters.Locations.TryGetValue(locationIndex, out UpdateLocation value);
            bool client = NetworkManager.IsClientRunning;
            //如果这里一直执行会阻塞地形更新
            if (contentDistance != value.ContentDistance
            || visibilityDistance != value.VisibilityDistance
            || value.LastChunksUpdateCenter is not Vector3 lastPosition
            || Vector2.DistanceSquared(position.XZ, lastPosition.XZ) > 64f
            || (Terrain.ToCell(position.Y) >> VoxelChunk.SizeBits) != (Terrain.ToCell(lastPosition.Y) >> VoxelChunk.SizeBits)
            || (client && Time.PeriodicEvent(2.0, 0.0))) {
                value.Position = position;
                value.VisibilityDistance = visibilityDistance;
                value.ContentDistance = contentDistance;
                value.LastChunksUpdateCenter = position;
                m_pendingLocations[locationIndex] = value;
                if (client) {
                    m_pendingNetworkLocations.Add(locationIndex);
                }
            }
        }

        public virtual void RemoveUpdateLocation(int locationIndex) {
            m_pendingLocations[locationIndex] = null;
            m_pendingNetworkLocations.Remove(locationIndex);
        }

        List<UpdateLocation> ApplyPendingUpdateLocations() {
            if (m_pendingLocations.Count == 0) {
                return null;
            }
            List<UpdateLocation> networkLocations = null;
            foreach ((int index, UpdateLocation? pending) in m_pendingLocations) {
                if (pending is UpdateLocation location) {
                    m_updateParameters.Locations[index] = location;
                    if (m_pendingNetworkLocations.Contains(index)) {
                        (networkLocations ??= []).Add(location);
                    }
                }
                else {
                    m_updateParameters.Locations.Remove(index);
                }
            }
            if (AllocateAndFreeChunks(m_updateParameters.Locations.Values.ToArray())) {
                m_updateParameters.Chunks = m_terrain.AllocatedColumns;
            }
            m_pendingLocations.Clear();
            m_pendingNetworkLocations.Clear();
            return networkLocations;
        }

        void SendCommittedNetworkLocations(List<UpdateLocation> locations) {
            if (locations == null || !NetworkManager.IsClientRunning) {
                return;
            }
            // 分段请求已生效，也已释放更新事件。服务端返回的分段可以立即进入本地地形。
            foreach (UpdateLocation location in locations) {
                ModsManager.HookAction("OnNetworkTerrainPlayerLocationUpdate",
                    loader => loader.OnNetworkTerrainPlayerLocationUpdate(this, location));
            }
        }

        public virtual float GetUpdateProgress(int locationIndex, float visibilityDistance, float contentDistance) {
            int num = 0;
            int num2 = 0;
            if (m_updateParameters.Locations.TryGetValue(locationIndex, out UpdateLocation value)) {
                visibilityDistance = MathUtils.Max(MathUtils.Min(visibilityDistance, value.VisibilityDistance) - m_updateHysteresis - 0.1f, 0f);
                contentDistance = MathUtils.Max(MathUtils.Min(contentDistance, value.ContentDistance) - m_updateHysteresis - 0.1f, 0f);
                float num3 = MathUtils.Sqr(visibilityDistance);
                float num4 = MathUtils.Sqr(contentDistance);
                float v = MathUtils.Max(visibilityDistance, contentDistance);
                Point2 point = Terrain.ToChunk(value.Center - new Vector2(v));
                Point2 point2 = Terrain.ToChunk(value.Center + new Vector2(v));
                for (int i = point.X; i <= point2.X; i++) {
                    for (int j = point.Y; j <= point2.Y; j++) {
                        TerrainColumn chunkAtCoords = m_terrain.GetColumnAtCoords(i, j);
                        float num5 = Vector2.DistanceSquared(
                            v2: new Vector2((i + 0.5f) * TerrainColumn.Size, (j + 0.5f) * TerrainColumn.Size),
                            v1: value.Center
                        );
                        if (num5 <= num3) {
                            if (chunkAtCoords == null
                                || chunkAtCoords.State < TerrainColumnState.Valid) {
                                num2++;
                            }
                            else {
                                num++;
                            }
                        }
                        else if (num5 <= num4) {
                            if (chunkAtCoords == null
                                || chunkAtCoords.State < TerrainColumnState.InvalidLight) {
                                num2++;
                            }
                            else {
                                num++;
                            }
                        }
                    }
                }
                return num2 <= 0 ? 1f : num / (float)(num2 + num);
            }
            return 0f;
        }

        public static bool IsChunkInRange(Point2 column, in UpdateLocation location) =>
            VoxelStreamingWindow.ContainsColumn(location.Center, column, location.ContentDistance);

        public static bool IsChunkInRange(Point2 column, UpdateLocation[] locations) {
            for (int i = 0; i < locations.Length; i++) {
                if (IsChunkInRange(column, in locations[i])) {
                    return true;
                }
            }
            return false;
        }

        public virtual bool AllocateAndFreeChunks(UpdateLocation[] locations) {
            bool result = false;
            TerrainColumn[] allocatedChunks = m_terrain.AllocatedColumns;
            foreach (TerrainColumn terrainChunk in allocatedChunks) {
                if (!IsChunkInRange(terrainChunk.Coords, locations)) {
                    bool noToFree = false;
                    ModsManager.HookAction(
                        "ToFreeChunks",
                        modLoader => {
                            modLoader.ToFreeChunks(this, terrainChunk, out bool keepWorking);
                            noToFree |= keepWorking;
                            return false;
                        }
                    );
                    if (noToFree) {
                        continue;
                    }
                    result = true;
                    foreach (SubsystemBlockBehavior blockBehavior in m_subsystemBlockBehaviors.BlockBehaviors) {
                        blockBehavior.OnChunkDiscarding(terrainChunk);
                    }
                    m_subsystemTerrain.TerrainSerializer.SaveChunk(terrainChunk);
                    m_terrain.FreeColumn(terrainChunk);
                    lock (m_networkShaftChangesLock) {
                        terrainChunk.TracksNetworkShaftChanges = false;
                        m_networkShaftChanges.Remove(terrainChunk);
                    }
                }
            }
            foreach (UpdateLocation location in locations) {
                foreach (Point2 coordinates in VoxelStreamingWindow.EnumerateColumns(location.Center, location.ContentDistance)) {
                    if (m_terrain.GetColumnAtCoords(coordinates) == null) {
                        result = true;
                        m_terrain.AllocateColumn(coordinates.X, coordinates.Y);
                        DowngradeChunkNeighborhoodState(coordinates, 0, TerrainColumnState.NotLoaded, false);
                        DowngradeChunkNeighborhoodState(coordinates, 1, TerrainColumnState.InvalidLight, false);
                    }
                }
            }
            ModsManager.HookAction(
                "ToAllocateChunks",
                modLoader => {
                    bool modification = modLoader.ToAllocateChunks(this, locations);
                    result |= modification;
                    return false;
                }
            );
            UpdateSectionDemand(locations);
            return result;
        }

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

        readonly record struct SectionDemand(Vector2 Center, double VisibilityRadiusSquared, double ContentRadiusSquared,
            uint VisibleSections, uint ContentSections);

        void UpdateSectionDemand(ReadOnlySpan<UpdateLocation> locations) {
            ReadOnlySpan<TerrainColumn> columns = m_terrain.AllocatedColumns;
            Span<SectionDemand> demands = locations.Length <= 32 ? stackalloc SectionDemand[locations.Length] : new SectionDemand[locations.Length];
            for (int index = 0; index < locations.Length; index++) {
                UpdateLocation location = locations[index];
                float verticalDistance = Math.Clamp(location.VisibilityDistance, VoxelChunk.Size, MaximumVerticalGeometryDistance);
                uint visibleSections = GetRequestedSectionMask(location.Position, location.VisibilityDistance, verticalDistance);
                uint contentSections = GetRequestedSectionMask(location.Position, location.ContentDistance,
                    GetVerticalContentDistance(location.ContentDistance));
                demands[index] = new SectionDemand(location.Center, (double)location.VisibilityDistance * location.VisibilityDistance,
                    (double)location.ContentDistance * location.ContentDistance, visibleSections, contentSections);
            }

            bool client = NetworkManager.IsClientRunning;
            foreach (TerrainColumn column in columns) {
                uint requested = 0;
                uint content = 0;
                foreach (ref readonly SectionDemand demand in demands) {
                    double distanceSquared = VoxelStreamingWindow.GetSquaredColumnDistance(demand.Center, column.Coords);
                    if (distanceSquared <= demand.VisibilityRadiusSquared) {
                        requested |= demand.VisibleSections;
                    }
                    if (distanceSquared <= demand.ContentRadiusSquared) {
                        content |= demand.ContentSections;
                    }
                }
                uint previousContent = column.RequestedSectionMask;
                column.RequestedSectionMask = content;
                if (column.UsesLocalSectionStreaming || client) {
                    column.NotifiedSectionMask &= content;
                }
                if (column.UsesLocalSectionStreaming && previousContent != content) {
                    column.State = TerrainColumnState.NotLoaded;
                    column.WasDowngraded = true;
                }
                if (client) {
                    uint expired = column.NetworkSectionMask & ~content;
                    for (int section = 0; section < TerrainColumn.SlicesCount && expired != 0; section++) {
                        uint bit = 1u << section;
                        if ((expired & bit) != 0) {
                            column.ClearGeneratedSection(section);
                            expired &= ~bit;
                        }
                    }
                    column.NetworkSectionMask &= content;
                    if ((column.NetworkSectionMask & content) != content && column.IsLoaded) {
                        column.IsLoaded = false;
                        column.State = TerrainColumnState.NotLoaded;
                        column.WasDowngraded = true;
                    }
                }
                uint previous = column.VisibleSectionMask;
                if (previous == requested) {
                    continue;
                }
                column.VisibleSectionMask = requested;
                uint evicted = previous & ~requested;
                if (evicted != 0) {
                    lock (column.Geometry) {
                        for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
                            if ((evicted & (1u << section)) != 0) {
                                Utilities.Dispose(ref column.ChunkSliceGeometries[section]);
                                column.SliceContentsHashes[section] = 0;
                                column.GeneratedSliceContentsHashes[section] = 0;
                            }
                        }
                        column.NewGeometryData = true;
                    }
                }
                if ((requested & ~previous) != 0 && (!client || column.IsLoaded)) {
                    if (column.State > TerrainColumnState.InvalidVertices1) {
                        column.State = TerrainColumnState.InvalidVertices1;
                    }
                    column.WasDowngraded = true;
                }
            }
        }
    }
}
