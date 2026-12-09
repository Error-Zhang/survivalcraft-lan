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
        UpdateLocation[] m_locationSnapshot = [];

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
            UpdateLocation value = m_pendingLocations.TryGetValue(locationIndex, out UpdateLocation? pending)
                ? pending.GetValueOrDefault()
                : m_updateParameters.Locations.GetValueOrDefault(locationIndex);
            bool client = NetworkManager.IsClientRunning;
            // 水平位置保留原有滞后范围，高度窗口变化时立即更新需求。
            if (contentDistance != value.ContentDistance
            || visibilityDistance != value.VisibilityDistance
            || value.LastChunksUpdateCenter is not Vector3 lastPosition
            || Vector2.DistanceSquared(position.XZ, lastPosition.XZ) > 64f
            || (Terrain.ToCell(position.Y) >> VoxelChunk.SizeBits) != (Terrain.ToCell(lastPosition.Y) >> VoxelChunk.SizeBits)
            || (position.Y != value.Position.Y
                && (GetVisibleSectionMask(position.Y, visibilityDistance) != GetVisibleSectionMask(value.Position.Y, visibilityDistance)
                    || GetContentSectionMask(position.Y, contentDistance) != GetContentSectionMask(value.Position.Y, contentDistance)))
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
            int locationCount = m_updateParameters.Locations.Count;
            if (m_locationSnapshot.Length != locationCount) {
                m_locationSnapshot = new UpdateLocation[locationCount];
            }
            m_updateParameters.Locations.Values.CopyTo(m_locationSnapshot, 0);
            if (AllocateAndFreeChunks(m_locationSnapshot)) {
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
            UpdateLocation? location = m_pendingLocations.TryGetValue(locationIndex, out UpdateLocation? pending)
                ? pending
                : m_updateParameters.Locations.TryGetValue(locationIndex, out UpdateLocation committed) ? committed : null;
            if (location is not UpdateLocation target) {
                return 0f;
            }

            uint contentSections = GetContentSectionMask(target.Position.Y, target.ContentDistance);
            if (contentSections == 0) {
                return 1f;
            }
            uint visibleSections = GetVisibleSectionMask(target.Position.Y, target.VisibilityDistance);

            visibilityDistance = MathF.Max(MathF.Min(visibilityDistance, target.VisibilityDistance) - m_updateHysteresis - 0.1f, 0f);
            contentDistance = MathF.Max(MathF.Min(contentDistance, target.ContentDistance) - m_updateHysteresis - 0.1f, 0f);
            double visibilityRadiusSquared = (double)visibilityDistance * visibilityDistance;
            double contentRadiusSquared = (double)contentDistance * contentDistance;
            float radius = visibleSections == 0 ? contentDistance : MathF.Max(visibilityDistance, contentDistance);
            VoxelStreamingWindow.GetColumnBounds(target.Center, radius, out Point2 first, out Point2 last);

            int requested = 0;
            int ready = 0;
            for (int x = first.X; x <= last.X; x++) {
                for (int z = first.Y; z <= last.Y; z++) {
                    Point2 coordinates = new(x, z);
                    double distanceSquared = VoxelStreamingWindow.GetSquaredColumnDistance(target.Center, coordinates);
                    uint renderMask = distanceSquared <= visibilityRadiusSquared ? visibleSections : 0;
                    uint contentMask = distanceSquared <= contentRadiusSquared ? contentSections : 0;
                    uint required = contentMask | renderMask;
                    if (required == 0) {
                        continue;
                    }

                    requested++;
                    TerrainColumn column = m_terrain.GetColumnAtCoords(coordinates);
                    TerrainColumnState minimumState = renderMask != 0 ? TerrainColumnState.Valid : TerrainColumnState.InvalidLight;
                    if (column != null && column.State >= minimumState
                        && (GetResidentSectionMask(column) & required) == required
                        && (column.VisibleSectionMask & renderMask) == renderMask) {
                        ready++;
                    }
                }
            }
            return requested == 0 ? 1f : ready / (float)requested;
        }

        public static bool IsChunkInRange(Point2 column, in UpdateLocation location) =>
            GetContentSectionMask(location.Position.Y, location.ContentDistance) != 0
            && VoxelStreamingWindow.ContainsColumn(location.Center, column, location.ContentDistance);

        public static bool IsChunkInRange(Point2 column, UpdateLocation[] locations) {
            for (int i = 0; i < locations.Length; i++) {
                if (IsChunkInRange(column, in locations[i])) {
                    return true;
                }
            }
            return false;
        }

        public virtual bool AllocateAndFreeChunks(UpdateLocation[] locations) {
            Span<SectionDemand> demands = locations.Length <= 32 ? stackalloc SectionDemand[locations.Length] : new SectionDemand[locations.Length];
            PrepareSectionDemands(locations, demands);

            bool result = false;
            TerrainColumn[] allocatedChunks = m_terrain.AllocatedColumns;
            foreach (TerrainColumn terrainChunk in allocatedChunks) {
                if (!HasColumnDemand(terrainChunk.Coords, demands)) {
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
            for (int index = 0; index < locations.Length; index++) {
                if (demands[index].ContentSections == 0) {
                    continue;
                }
                UpdateLocation location = locations[index];
                foreach (Point2 coordinates in VoxelStreamingWindow.EnumerateColumns(location.Center, location.ContentDistance)) {
                    if (m_terrain.GetColumnAtCoords(coordinates) == null) {
                        result = true;
                        m_terrain.AllocateColumn(coordinates.X, coordinates.Y);
                        DowngradeChunkNeighborhoodState(coordinates, 0, TerrainColumnState.NotLoaded, false);
                        DowngradeChunkNeighborhoodState(coordinates, 1, TerrainColumnState.InvalidLight, false);
                    }
                }
            }
            bool ranAllocationHook = false;
            ModsManager.HookAction(
                "ToAllocateChunks",
                modLoader => {
                    ranAllocationHook = true;
                    bool modification = modLoader.ToAllocateChunks(this, locations);
                    result |= modification;
                    return false;
                }
            );
            if (ranAllocationHook) {
                PrepareSectionDemands(locations, demands);
            }
            UpdateSectionDemand(demands);
            return result;
        }

        static float GetVerticalContentDistance(float distance) =>
            Math.Clamp(distance + VoxelChunk.Size, 2 * VoxelChunk.Size, MaximumVerticalContentDistance);

        static uint GetVisibleSectionMask(float y, float distance) => GameRuntimeServices.IsHeadless
            ? 0
            : GetRequestedSectionMask(y, Math.Clamp(distance, VoxelChunk.Size, MaximumVerticalGeometryDistance));

        static uint GetContentSectionMask(float y, float distance) =>
            GetRequestedSectionMask(y, GetVerticalContentDistance(distance));

        static uint GetRequestedSectionMask(float y, float verticalDistance) {
            if (!float.IsFinite(y) || !float.IsFinite(verticalDistance)) {
                return 0;
            }
            VoxelStreamingWindow window = new(new Vector3(0f, y, 0f), 0f, verticalDistance);
            window.GetVerticalBounds(Terrain.WorldHeight, out int first, out int last);
            return first > last ? 0u : ((1u << (last - first + 1)) - 1) << first;
        }

        readonly record struct SectionDemand(Vector2 Center, double VisibilityRadiusSquared, double ContentRadiusSquared,
            uint VisibleSections, uint ContentSections);

        static void PrepareSectionDemands(ReadOnlySpan<UpdateLocation> locations, Span<SectionDemand> demands) {
            for (int index = 0; index < locations.Length; index++) {
                UpdateLocation location = locations[index];
                uint visibleSections = GetVisibleSectionMask(location.Position.Y, location.VisibilityDistance);
                uint contentSections = GetContentSectionMask(location.Position.Y, location.ContentDistance);
                demands[index] = new SectionDemand(location.Center, (double)location.VisibilityDistance * location.VisibilityDistance,
                    (double)location.ContentDistance * location.ContentDistance, visibleSections, contentSections);
            }
        }

        static bool HasColumnDemand(Point2 column, ReadOnlySpan<SectionDemand> demands) {
            foreach (ref readonly SectionDemand demand in demands) {
                if (demand.ContentSections != 0
                    && VoxelStreamingWindow.GetSquaredColumnDistance(demand.Center, column) <= demand.ContentRadiusSquared) {
                    return true;
                }
            }
            return false;
        }

        void UpdateSectionDemand(ReadOnlySpan<SectionDemand> demands) {
            bool client = NetworkManager.IsClientRunning;
            foreach (TerrainColumn column in m_terrain.AllocatedColumns) {
                uint requested = 0;
                uint content = 0;
                foreach (ref readonly SectionDemand demand in demands) {
                    if (demand.ContentSections == 0) {
                        continue;
                    }
                    double distanceSquared = VoxelStreamingWindow.GetSquaredColumnDistance(demand.Center, column.Coords);
                    if (distanceSquared <= demand.VisibilityRadiusSquared) {
                        requested |= demand.VisibleSections;
                    }
                    if (distanceSquared <= demand.ContentRadiusSquared) {
                        content |= demand.ContentSections;
                    }
                }
                uint previousContent = column.RequestedSectionMask;
                if (!client && content == 0 && column.UsesLocalSectionStreaming && column.ResidentSectionMask != 0) {
                    // 模组可保留列对象。没有高度需求时仍按常规保存和卸载驻留分段。
                    lock (column.SectionMutationLock) {
                        EvictLocalSections(column, m_subsystemTerrain.TerrainSerializer, 0);
                    }
                }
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
                    column.Geometry?.RemoveSections(evicted);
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
