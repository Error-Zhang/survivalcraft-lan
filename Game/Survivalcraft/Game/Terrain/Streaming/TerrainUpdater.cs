using Engine;
using Engine.Voxels;

namespace Game {
    public partial class TerrainUpdater {
        public class UpdateStatistics {
            public static int m_counter;

            public double FindBestChunkTime;

            public int FindBestChunkCount;

            public double LoadingTime;

            public int LoadingCount;

            public double ContentsTime1;

            public int ContentsCount1;

            public double ContentsTime2;

            public int ContentsCount2;

            public double ContentsTime3;

            public int ContentsCount3;

            public double ContentsTime4;

            public int ContentsCount4;

            public double LightTime;

            public int LightCount;

            public double LightSourcesTime;

            public int LightSourcesCount;

            public double LightPropagateTime;

            public int LightPropagateCount;

            public int LightSourceInstancesCount;

            public double VerticesTime1;

            public int VerticesCount1;

            public double VerticesTime2;

            public int VerticesCount2;

            public int HashCount;

            public double HashTime;

            public int GeneratedSlices;

            public int SkippedSlices;

            public virtual void Log() {
                Engine.Log.Information("Terrain Update #{0}", m_counter++);
                if (FindBestChunkCount > 0) {
                    Engine.Log.Information("    FindBestChunk:          {0:0.0}ms ({1}x)", FindBestChunkTime * 1000.0, FindBestChunkCount);
                }
                if (LoadingCount > 0) {
                    Engine.Log.Information("    Loading:                {0:0.0}ms ({1}x)", LoadingTime * 1000.0, LoadingCount);
                }
                if (ContentsCount1 > 0) {
                    Engine.Log.Information("    Contents1:              {0:0.0}ms ({1}x)", ContentsTime1 * 1000.0, ContentsCount1);
                }
                if (ContentsCount2 > 0) {
                    Engine.Log.Information("    Contents2:              {0:0.0}ms ({1}x)", ContentsTime2 * 1000.0, ContentsCount2);
                }
                if (ContentsCount3 > 0) {
                    Engine.Log.Information("    Contents3:              {0:0.0}ms ({1}x)", ContentsTime3 * 1000.0, ContentsCount3);
                }
                if (ContentsCount4 > 0) {
                    Engine.Log.Information("    Contents4:              {0:0.0}ms ({1}x)", ContentsTime4 * 1000.0, ContentsCount4);
                }
                if (LightCount > 0) {
                    Engine.Log.Information("    Light:                  {0:0.0}ms ({1}x)", LightTime * 1000.0, LightCount);
                }
                if (LightSourcesCount > 0) {
                    Engine.Log.Information("    LightSources:           {0:0.0}ms ({1}x)", LightSourcesTime * 1000.0, LightSourcesCount);
                }
                if (LightPropagateCount > 0) {
                    Engine.Log.Information(
                        "    LightPropagate:         {0:0.0}ms ({1}x) {2} ls",
                        LightPropagateTime * 1000.0,
                        LightPropagateCount,
                        LightSourceInstancesCount
                    );
                }
                if (VerticesCount1 > 0) {
                    Engine.Log.Information("    Vertices1:              {0:0.0}ms ({1}x)", VerticesTime1 * 1000.0, VerticesCount1);
                }
                if (VerticesCount2 > 0) {
                    Engine.Log.Information("    Vertices2:              {0:0.0}ms ({1}x)", VerticesTime2 * 1000.0, VerticesCount2);
                }
                if (VerticesCount1 + VerticesCount2 > 0) {
                    Engine.Log.Information(
                        "    AllVertices:            {0:0.0}ms ({1}x)",
                        (VerticesTime1 + VerticesTime2) * 1000.0,
                        VerticesCount1 + VerticesCount2
                    );
                }
                if (HashCount > 0) {
                    Engine.Log.Information("        Hash:               {0:0.0}ms ({1}x)", HashTime * 1000.0, HashCount);
                }
                if (GeneratedSlices > 0) {
                    Engine.Log.Information("        Generated Slices:   {0}/{1}", GeneratedSlices, GeneratedSlices + SkippedSlices);
                }
            }
        }

        public struct UpdateLocation {
            public Vector3 Position;

            public readonly Vector2 Center => Position.XZ;

            public Vector3? LastChunksUpdateCenter;

            public float VisibilityDistance;

            public float ContentDistance;
        }

        public struct UpdateParameters {
            public TerrainColumn[] Chunks;

            public Dictionary<int, UpdateLocation> Locations;
        }

        public struct LightSource {
            public int X;

            public int Y;

            public int Z;

            public int Light;
        }

        public FloatCurve TemperatureCurve = new(
            new Vector2(0f, 0f),
            new Vector2(0.125f, 0f),
            new Vector2(0.25f, 0f),
            new Vector2(0.375f, -4f),
            new Vector2(0.5f, -12f),
            new Vector2(0.625f, -24f),
            new Vector2(0.75f, -12f),
            new Vector2(0.875f, -4f),
            new Vector2(1f, 0f)
        );

        public FloatCurve HumidityCurve = new(
            new Vector2(0f, 0f),
            new Vector2(0.25f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0.75f, 0f),
            new Vector2(1f, 0f)
        );

        public const int m_lightAttenuationWithDistance = 1;

        public const float m_updateHysteresis = 8f;

        const int MaximumVerticalGeometryDistance = 4 * VoxelChunk.Size;
        const int MaximumVerticalContentDistance = MaximumVerticalGeometryDistance + VoxelChunk.Size;

        public SubsystemTerrain m_subsystemTerrain;

        BlockRegistrySnapshot Registry => m_subsystemTerrain.RuntimeServices.BlockRegistry;

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemSky m_subsystemSky;

        public SubsystemSeasons m_subsystemSeasons;

        public SubsystemAnimatedTextures m_subsystemAnimatedTextures;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

        public Terrain m_terrain;

        public DynamicArray<LightSource> m_lightSources = [];

        public UpdateStatistics m_statistics = new();

        public Task m_task;

        public AutoResetEvent m_updateEvent = new(true);

        public ManualResetEvent m_pauseEvent = new(true);

        public volatile bool m_quitUpdateThread;

        public bool m_unpauseUpdateThread;

        public object m_updateParametersLock = new();

        public object m_unpauseLock = new();

        public UpdateParameters m_updateParameters;

        public UpdateParameters m_threadUpdateParameters;

        public int m_lastSkylightValue;

        public int m_synchronousUpdateFrame;

        public Dictionary<int, UpdateLocation?> m_pendingLocations = [];
        readonly HashSet<int> m_pendingNetworkLocations = [];

        public static int ChunkUpdates;

        public static int SlowTerrainUpdate;

        public static bool LogTerrainUpdateStats = false;

        public AutoResetEvent UpdateEvent => m_updateEvent;

        public event Action<TerrainColumn> ChunkInitialized;

        public Dictionary<int, UpdateLocation> UpdateLocations => m_updateParameters.Locations;

        public TerrainUpdater(SubsystemTerrain subsystemTerrain) {
            ChunkUpdates = 0;
            m_subsystemTerrain = subsystemTerrain;
            m_subsystemGameInfo = m_subsystemTerrain.Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemSky = m_subsystemTerrain.Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemSeasons = m_subsystemTerrain.Project.FindSubsystem<SubsystemSeasons>(true);
            m_subsystemBlockBehaviors = m_subsystemTerrain.Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            m_subsystemAnimatedTextures = m_subsystemTerrain.Project.FindSubsystem<SubsystemAnimatedTextures>(true);
            m_terrain = subsystemTerrain.Terrain;
            m_updateParameters.Chunks = [];
            m_updateParameters.Locations = [];
            m_threadUpdateParameters.Chunks = [];
            m_threadUpdateParameters.Locations = [];
            SettingsManager.SettingChanged += SettingsManager_SettingChanged;
        }

        public virtual void Dispose() {
            SettingsManager.SettingChanged -= SettingsManager_SettingChanged;
            m_quitUpdateThread = true;
            UnpauseUpdateThread();
            m_updateEvent.Set();
            if (m_task != null) {
                m_task.Wait();
                m_task = null;
            }
            m_pauseEvent.Dispose();
            m_updateEvent.Dispose();
        }

        public virtual void RequestSynchronousUpdate() {
            m_synchronousUpdateFrame = Time.FrameIndex;
        }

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

        public virtual void Update() {
            if (m_subsystemSky.SkyLightValue != m_lastSkylightValue) {
                m_lastSkylightValue = m_subsystemSky.SkyLightValue;
                DowngradeAllChunksState(TerrainColumnState.InvalidLight, false);
            }
            int num = (int)MathF.Round(TemperatureCurve.Sample(m_subsystemGameInfo.WorldSettings.TimeOfYear));
            int num2 = (int)MathF.Round(HumidityCurve.Sample(m_subsystemGameInfo.WorldSettings.TimeOfYear));
            if (num != m_terrain.SeasonTemperature
                || num2 != m_terrain.SeasonHumidity) {
                m_terrain.SeasonTemperature = num;
                m_terrain.SeasonHumidity = num2;
                DowngradeAllChunksState(TerrainColumnState.InvalidVertices1, false);
            }
            if (!SettingsManager.MultithreadedTerrainUpdate || !GameManager.IsProjectAutoUpdateEnabled) {
                if (m_task != null) {
                    m_quitUpdateThread = true;
                    UnpauseUpdateThread();
                    m_updateEvent.Set();
                    m_task.Wait();
                    m_task = null;
                }
                double realTime = Time.RealTime;
                int steps = 0;
                while (!SynchronousUpdateFunction()
                    && (GameManager.IsProjectAutoUpdateEnabled ? Time.RealTime - realTime < 0.0099999997764825821 : ++steps < 8)) { }
            }
            else if (m_task == null) {
                m_quitUpdateThread = false;
                m_task = Task.Run(ThreadUpdateFunction);
                UnpauseUpdateThread();
                m_updateEvent.Set();
            }
            if (m_pendingLocations.Count > 0) {
                m_pauseEvent.Reset();
                if (m_updateEvent.WaitOne(0)) {
                    m_pauseEvent.Set();
                    List<UpdateLocation> networkLocations;
                    try {
                        networkLocations = ApplyPendingUpdateLocations();
                    }
                    finally {
                        m_updateEvent.Set();
                    }
                    SendCommittedNetworkLocations(networkLocations);
                }
            }
            if (Monitor.TryEnter(m_updateParametersLock, 0)) {
                try {
                    if (SendReceiveChunkStates()) {
                        UnpauseUpdateThread();
                    }
                }
                finally {
                    Monitor.Exit(m_updateParametersLock);
                }
            }
            foreach (TerrainColumn terrainChunk in m_terrain.AllocatedColumns) {
                if (terrainChunk.State >= TerrainColumnState.InvalidVertices1
                    && (GetResidentSectionMask(terrainChunk) & ~terrainChunk.NotifiedSectionMask) != 0) {
                    NotifyBlockBehaviors(terrainChunk);
                }
            }
            SendRequestedNetworkSections();
        }

        public virtual void UpdateFullySynchronously() {
            if (m_task != null) {
                m_quitUpdateThread = true;
                UnpauseUpdateThread();
                m_updateEvent.Set();
                m_task.Wait();
                m_task = null;
            }
            m_updateEvent.WaitOne();
            List<UpdateLocation> networkLocations;
            try {
                networkLocations = ApplyPendingUpdateLocations();
                // 位置变更提出的降级必须先交给更新阶段，才能在本次同步推进中重新加载。
                SendReceiveChunkStates();
                while (!SynchronousUpdateFunction()) { }
                SendReceiveChunkStatesThread();
                SendReceiveChunkStates();
            }
            finally {
                m_updateEvent.Set();
            }
            SendCommittedNetworkLocations(networkLocations);
        }

        public virtual void PrepareForDrawing(Camera camera) {
            SetUpdateLocation(camera.GameWidget.PlayerData.PlayerIndex, camera.ViewPosition, m_subsystemSky.VisibilityRange, 64f);
            if (m_synchronousUpdateFrame == Time.FrameIndex) {
                List<TerrainColumn> list = DetermineSynchronousUpdateChunks(camera.ViewPosition, camera.ViewDirection);
                if (list.Count > 0) {
                    m_updateEvent.WaitOne();
                    try {
                        SendReceiveChunkStates();
                        SendReceiveChunkStatesThread();
                        foreach (TerrainColumn item in list) {
                            while (item.ThreadState < TerrainColumnState.Valid) {
                                TerrainColumnState previousState = item.ThreadState;
                                UpdateChunkSingleStep(item, m_subsystemSky.SkyLightValue);
                                if (item.ThreadState <= previousState) {
                                    break;
                                }
                            }
                        }
                        SendReceiveChunkStatesThread();
                        SendReceiveChunkStates();
                    }
                    finally {
                        m_updateEvent.Set();
                    }
                }
            }
        }

        public virtual void DowngradeChunkNeighborhoodState(Point2 coordinates, int radius, TerrainColumnState state, bool forceGeometryRegeneration) {
            for (int i = -radius; i <= radius; i++) {
                for (int j = -radius; j <= radius; j++) {
                    TerrainColumn chunkAtCoords = m_terrain.GetColumnAtCoords(coordinates.X + i, coordinates.Y + j);
                    if (chunkAtCoords == null) {
                        continue;
                    }
                    if (chunkAtCoords.State > state) {
                        chunkAtCoords.State = state;
                        if (forceGeometryRegeneration) {
                            chunkAtCoords.InvalidateSliceContentsHashes();
                        }
                    }
                    chunkAtCoords.WasDowngraded = true;
                }
            }
        }

        public virtual void DowngradeAllChunksState(TerrainColumnState state, bool forceGeometryRegeneration) {
            TerrainColumn[] allocatedChunks = m_terrain.AllocatedColumns;
            foreach (TerrainColumn terrainChunk in allocatedChunks) {
                if (terrainChunk.State > state) {
                    terrainChunk.State = state;
                    if (forceGeometryRegeneration) {
                        terrainChunk.InvalidateSliceContentsHashes();
                    }
                }
                terrainChunk.WasDowngraded = true;
            }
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
            UpdateSectionGeometryDemand(locations);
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

        void UpdateSectionGeometryDemand(ReadOnlySpan<UpdateLocation> locations) {
            ReadOnlySpan<TerrainColumn> columns = m_terrain.AllocatedColumns;
            Span<uint> visibleSections = locations.Length <= 32 ? stackalloc uint[locations.Length] : new uint[locations.Length];
            Span<uint> contentSections = locations.Length <= 32 ? stackalloc uint[locations.Length] : new uint[locations.Length];
            for (int index = 0; index < locations.Length; index++) {
                UpdateLocation location = locations[index];
                float verticalDistance = Math.Clamp(location.VisibilityDistance, VoxelChunk.Size, MaximumVerticalGeometryDistance);
                visibleSections[index] = GetRequestedSectionMask(location.Position, location.VisibilityDistance, verticalDistance);
                contentSections[index] = GetRequestedSectionMask(location.Position, location.ContentDistance,
                    GetVerticalContentDistance(location.ContentDistance));
            }

            foreach (TerrainColumn column in columns) {
                uint requested = 0;
                uint content = 0;
                for (int index = 0; index < locations.Length; index++) {
                    UpdateLocation location = locations[index];
                    if (VoxelStreamingWindow.ContainsColumn(location.Center, column.Coords, location.VisibilityDistance)) {
                        requested |= visibleSections[index];
                    }
                    if (VoxelStreamingWindow.ContainsColumn(location.Center, column.Coords, location.ContentDistance)) {
                        content |= contentSections[index];
                    }
                }
                uint previousContent = column.RequestedSectionMask;
                column.RequestedSectionMask = content;
                if (column.UsesLocalSectionStreaming || NetworkManager.IsClientRunning) {
                    column.NotifiedSectionMask &= content;
                }
                if (column.UsesLocalSectionStreaming && previousContent != content) {
                    column.State = TerrainColumnState.NotLoaded;
                    column.WasDowngraded = true;
                }
                if (NetworkManager.IsClientRunning) {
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
                if ((requested & ~previous) != 0 && (!NetworkManager.IsClientRunning || column.IsLoaded)) {
                    if (column.State > TerrainColumnState.InvalidVertices1) {
                        column.State = TerrainColumnState.InvalidVertices1;
                    }
                    column.WasDowngraded = true;
                }
            }
        }

        public virtual bool SendReceiveChunkStates() {
            bool result = false;
            TerrainColumn[] chunks = m_updateParameters.Chunks;
            foreach (TerrainColumn terrainChunk in chunks) {
                if (terrainChunk.WasDowngraded) {
                    terrainChunk.DowngradedState = terrainChunk.State;
                    terrainChunk.WasDowngraded = false;
                    result = true;
                }
                else if (terrainChunk.UpgradedState.HasValue) {
                    terrainChunk.State = terrainChunk.UpgradedState.Value;
                }
                terrainChunk.UpgradedState = null;
            }
            return result;
        }

        public virtual void SendReceiveChunkStatesThread() {
            TerrainColumn[] chunks = m_threadUpdateParameters.Chunks;
            foreach (TerrainColumn terrainChunk in chunks) {
                if (terrainChunk.DowngradedState.HasValue) {
                    terrainChunk.ThreadState = terrainChunk.DowngradedState.Value;
                    terrainChunk.DowngradedState = null;
                }
                else if (terrainChunk.WasUpgraded) {
                    terrainChunk.UpgradedState = terrainChunk.ThreadState;
                }
                terrainChunk.WasUpgraded = false;
            }
        }

        public virtual void ThreadUpdateFunction() {
            while (!m_quitUpdateThread) {
                m_pauseEvent.WaitOne();
                m_updateEvent.WaitOne();
                try {
                    if (SynchronousUpdateFunction()) {
                        lock (m_unpauseLock) {
                            if (!m_unpauseUpdateThread) {
                                m_pauseEvent.Reset();
                            }
                            m_unpauseUpdateThread = false;
                        }
                    }
                }
                catch (Exception e) {
                    Log.Error(e.ToString());
                }
                finally {
                    m_updateEvent.Set();
                }
            }
        }

        public virtual bool SynchronousUpdateFunction() {
            lock (m_updateParametersLock) {
                m_threadUpdateParameters = m_updateParameters;
                SendReceiveChunkStatesThread();
            }
            TerrainColumn terrainChunk = FindBestChunkToUpdate(out TerrainColumnState desiredState);
            if (terrainChunk != null) {
                double realTime = Time.RealTime;
                int steps = 0;
                do {
                    UpdateChunkSingleStep(terrainChunk, m_subsystemSky.SkyLightValue);
                }
                while (terrainChunk.ThreadState < desiredState
                    && (GameManager.IsProjectAutoUpdateEnabled ? Time.RealTime - realTime < 0.01 : ++steps < 16));
                return false;
            }
            if (LogTerrainUpdateStats) {
                m_statistics.Log();
                m_statistics = new UpdateStatistics();
            }
            return true;
        }

        public virtual TerrainColumn FindBestChunkToUpdate(out TerrainColumnState desiredState) {
            double startTime = Time.RealTime;
            Dictionary<int, UpdateLocation>.ValueCollection locations = m_threadUpdateParameters.Locations.Values;
            float nearestDistanceSquared = float.MaxValue;
            TerrainColumn nearest = null;
            desiredState = TerrainColumnState.NotLoaded;
            bool client = NetworkManager.IsClientRunning;
            foreach (TerrainColumn column in m_threadUpdateParameters.Chunks) {
                if (column.ThreadState >= TerrainColumnState.Valid
                    || (client && column.ThreadState == TerrainColumnState.NotLoaded)) {
                    continue;
                }
                foreach (UpdateLocation location in locations) {
                    float distanceSquared = Vector2.DistanceSquared(location.Center, column.Center);
                    if (distanceSquared >= nearestDistanceSquared) {
                        continue;
                    }
                    if (distanceSquared <= MathUtils.Sqr(location.VisibilityDistance)) {
                        desiredState = TerrainColumnState.Valid;
                    }
                    else if (column.ThreadState < TerrainColumnState.InvalidVertices1
                        && distanceSquared <= MathUtils.Sqr(location.ContentDistance)) {
                        desiredState = TerrainColumnState.InvalidVertices1;
                    }
                    else {
                        continue;
                    }
                    nearestDistanceSquared = distanceSquared;
                    nearest = column;
                }
            }
            m_statistics.FindBestChunkTime += Time.RealTime - startTime;
            m_statistics.FindBestChunkCount++;
            return nearest;
        }

        public virtual List<TerrainColumn> DetermineSynchronousUpdateChunks(Vector3 viewPosition, Vector3 viewDirection) {
            Vector3 vector = Vector3.Normalize(Vector3.Cross(viewDirection, Vector3.UnitY));
            Vector3 v = Vector3.Normalize(Vector3.Cross(viewDirection, vector));
            Vector3[] obj = new Vector3[6] {
                viewPosition,
                viewPosition + 6f * viewDirection,
                viewPosition + 6f * viewDirection - 6f * vector,
                viewPosition + 6f * viewDirection + 6f * vector,
                viewPosition + 6f * viewDirection - 2f * v,
                viewPosition + 6f * viewDirection + 2f * v
            };
            List<TerrainColumn> list = new List<TerrainColumn>();
            Vector3[] array = obj;
            for (int i = 0; i < array.Length; i++) {
                Vector3 vector2 = array[i];
                TerrainColumn chunkAtCell = m_terrain.GetColumnAtCell(Terrain.ToCell(vector2.X), Terrain.ToCell(vector2.Z));
                if (chunkAtCell != null
                    && chunkAtCell.State < TerrainColumnState.Valid
                    && !list.Contains(chunkAtCell)) {
                    list.Add(chunkAtCell);
                }
            }
            return list;
        }

        // Server-owned terrain streaming state, derived solely from TerrainViewDistance.
        public virtual void UpdateChunkSingleStep(TerrainColumn chunk, int skylightValue) {
            ITerrainContentsGenerator generator = m_subsystemTerrain.TerrainContentsGenerator;
            switch (chunk.ThreadState) {
                case TerrainColumnState.NotLoaded: {
                        double realTime19 = Time.RealTime;
                        if (NetworkManager.IsClientRunning) {
                            chunk.WasUpgraded = true;
                        }
                        else {
                            if (TryLoadLocalSections(chunk)) {
                                chunk.ThreadState = TerrainColumnState.InvalidLight;
                                chunk.WasUpgraded = true;
                                double realTime20 = Time.RealTime;
                                chunk.IsLoaded = true;
                                m_statistics.LoadingCount++;
                                m_statistics.LoadingTime += realTime20 - realTime19;
                            }
                            else {
                                chunk.ThreadState = TerrainColumnState.InvalidContents1;
                                chunk.WasUpgraded = true;
                            }
                        }
                        break;
                    }
                case TerrainColumnState.InvalidContents1: {
                        double realTime17 = Time.RealTime;
                        ((IColumnTerrainContentsGenerator)generator).GenerateChunkContentsPass1(chunk);
                        chunk.ThreadState = TerrainColumnState.InvalidContents2;
                        chunk.WasUpgraded = true;
                        double realTime18 = Time.RealTime;
                        m_statistics.ContentsCount1++;
                        m_statistics.ContentsTime1 += realTime18 - realTime17;
                        break;
                    }
                case TerrainColumnState.InvalidContents2: {
                        double realTime15 = Time.RealTime;
                        ((IColumnTerrainContentsGenerator)generator).GenerateChunkContentsPass2(chunk);
                        chunk.ThreadState = TerrainColumnState.InvalidContents3;
                        chunk.WasUpgraded = true;
                        double realTime16 = Time.RealTime;
                        m_statistics.ContentsCount2++;
                        m_statistics.ContentsTime2 += realTime16 - realTime15;
                        break;
                    }
                case TerrainColumnState.InvalidContents3: {
                        double realTime13 = Time.RealTime;
                        ((IColumnTerrainContentsGenerator)generator).GenerateChunkContentsPass3(chunk);
                        chunk.PendingColumnEdits = false;
                        chunk.ThreadState = TerrainColumnState.InvalidContents4;
                        chunk.WasUpgraded = true;
                        double realTime14 = Time.RealTime;
                        m_statistics.ContentsCount3++;
                        m_statistics.ContentsTime3 += realTime14 - realTime13;
                        break;
                    }
                case TerrainColumnState.InvalidContents4: {
                        double realTime7 = Time.RealTime;
                        if (!chunk.PendingColumnEdits) {
                            ((IColumnTerrainContentsGenerator)generator).GenerateChunkContentsPass4(chunk);
                            ModsManager.HookAction(
                                "OnTerrainContentsGenerated",
                                modLoader => {
                                    modLoader.OnTerrainContentsGenerated(chunk);
                                    return false;
                                }
                            );
                            // 读取存档失败时保留生成进度，下一次只重试恢复编辑。
                            chunk.PendingColumnEdits = true;
                        }
                        m_subsystemTerrain.TerrainSerializer.RestoreColumnEdits(chunk);
                        chunk.PendingColumnEdits = false;
                        chunk.ThreadState = TerrainColumnState.InvalidLight;
                        chunk.WasUpgraded = true;
                        double realTime8 = Time.RealTime;
                        m_statistics.ContentsCount4++;
                        m_statistics.ContentsTime4 += realTime8 - realTime7;
                        break;
                    }
                case TerrainColumnState.InvalidLight: {
                        double realTime3 = Time.RealTime;
                        lock (chunk.SectionMutationLock) {
                            GenerateChunkSunLightAndHeight(chunk, skylightValue);
                        }
                        chunk.ThreadState = TerrainColumnState.InvalidPropagatedLight;
                        chunk.WasUpgraded = true;
                        double realTime4 = Time.RealTime;
                        m_statistics.LightCount++;
                        m_statistics.LightTime += realTime4 - realTime3;
                        break;
                    }
                case TerrainColumnState.InvalidPropagatedLight: {
                        for (int i = -1; i <= 1; i++) {
                            for (int j = -1; j <= 1; j++) {
                                TerrainColumn chunkAtCoords = m_terrain.GetColumnAtCoords(chunk.Coords.X + i, chunk.Coords.Y + j);
                                if (chunkAtCoords != null
                                    && chunkAtCoords.ThreadState < TerrainColumnState.InvalidPropagatedLight) {
                                    UpdateChunkSingleStep(chunkAtCoords, skylightValue);
                                    return;
                                }
                            }
                        }
                        double realTime9 = Time.RealTime;
                        m_lightSources.Count = 0;
                        GenerateChunkLightSources(chunk);
                        GenerateChunkEdgeLightSources(chunk, 0);
                        GenerateChunkEdgeLightSources(chunk, 1);
                        GenerateChunkEdgeLightSources(chunk, 2);
                        GenerateChunkEdgeLightSources(chunk, 3);
                        double realTime10 = Time.RealTime;
                        m_statistics.LightSourcesCount++;
                        m_statistics.LightSourcesTime += realTime10 - realTime9;
                        double realTime11 = Time.RealTime;
                        PropagateLightSources();
                        if (!NetworkManager.IsClientRunning) {
                            ParkSectionsAfterGeneration(chunk);
                        }
                        chunk.ThreadState = TerrainColumnState.InvalidVertices1;
                        chunk.WasUpgraded = true;
                        double realTime12 = Time.RealTime;
                        m_statistics.LightPropagateCount++;
                        m_statistics.LightSourceInstancesCount += m_lightSources.Count;
                        m_statistics.LightPropagateTime += realTime12 - realTime11;
                        break;
                    }
                case TerrainColumnState.InvalidVertices1: {
                        for (int k = -1; k <= 1; k++) {
                            for (int l = -1; l <= 1; l++) {
                                TerrainColumn chunkAtCoords2 = m_terrain.GetColumnAtCoords(chunk.Coords.X + k, chunk.Coords.Y + l);
                                if (chunkAtCoords2 != null
                                    && chunkAtCoords2.ThreadState < TerrainColumnState.InvalidVertices1) {
                                    UpdateChunkSingleStep(chunkAtCoords2, skylightValue);
                                    return;
                                }
                            }
                        }
                        CalculateChunkSliceContentsHashes(chunk);
                        double realTime5 = Time.RealTime;
                        lock (chunk.Geometry) {
                            chunk.NewGeometryData = false;
                            GenerateChunkVertices(chunk, 0);
                            ModsManager.HookAction(
                                "GenerateChunkVertices",
                                modLoader => {
                                    modLoader.GenerateChunkVertices(chunk, true);
                                    return true;
                                }
                            );
                        }
                        chunk.ThreadState = TerrainColumnState.InvalidVertices2;
                        chunk.WasUpgraded = true;
                        double realTime6 = Time.RealTime;
                        m_statistics.VerticesCount1++;
                        m_statistics.VerticesTime1 += realTime6 - realTime5;
                        break;
                    }
                case TerrainColumnState.InvalidVertices2: {
                        double realTime = Time.RealTime;
                        lock (chunk.Geometry) {
                            GenerateChunkVertices(chunk, 1);
                            ModsManager.HookAction(
                                "GenerateChunkVertices",
                                modLoader => {
                                    modLoader.GenerateChunkVertices(chunk, true);
                                    return false;
                                }
                            );
                            chunk.NewGeometryData = true;
                        }
                        chunk.ThreadState = TerrainColumnState.Valid;
                        chunk.WasUpgraded = true;
                        double realTime2 = Time.RealTime;
                        ChunkUpdates++;
                        m_statistics.VerticesCount2++;
                        m_statistics.VerticesTime2 += realTime2 - realTime;
                        break;
                    }
            }
        }

        public virtual void NotifyBlockBehaviors(TerrainColumn chunk) {
            if (!chunk.AreBehaviorsNotified) {
                chunk.AreBehaviorsNotified = true;
                ChunkInitialized?.Invoke(chunk);
                foreach (SubsystemBlockBehavior blockBehavior in m_subsystemBlockBehaviors.BlockBehaviors) {
                    blockBehavior.OnChunkInitialized(chunk);
                }
            }

            uint pendingSections = GetResidentSectionMask(chunk) & ~chunk.NotifiedSectionMask;
            for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
                uint bit = 1u << section;
                if ((pendingSections & bit) == 0) {
                    continue;
                }
                chunk.NotifiedSectionMask |= bit;
                VoxelChunk stored = chunk.GetStoredVoxelChunk(section);
                if (stored == null || (stored.TryGetUniformValue(out VoxelValue uniform) && uniform.BlockId == BuiltInBlocks.Air)) {
                    continue;
                }

                bool isLoaded = chunk.UsesLocalSectionStreaming ? (chunk.RestoredSectionMask & bit) != 0 : chunk.IsLoaded;
                int bottom = section * VoxelChunk.Size;
                int top = bottom + VoxelChunk.Size;
                for (int localX = 0; localX < TerrainColumn.Size; localX++) {
                    for (int localZ = 0; localZ < TerrainColumn.Size; localZ++) {
                        int x = localX + chunk.Origin.X;
                        int z = localZ + chunk.Origin.Y;
                        int index = TerrainColumn.CalculateCellIndex(localX, bottom, localZ);
                        for (int y = bottom; y < top; y++) {
                            long cellValue = chunk.GetCellValueFast(index++);
                            int contents = Terrain.ExtractContents(cellValue);
                            if (contents == BuiltInBlocks.Air) {
                                continue;
                            }
                            foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                                behavior.OnBlockGenerated(cellValue, x, y, z, isLoaded);
                            }
                        }
                    }
                }
            }
        }

        public virtual void UnpauseUpdateThread() {
            lock (m_unpauseLock) {
                m_unpauseUpdateThread = true;
                m_pauseEvent.Set();
            }
        }

        public virtual void SettingsManager_SettingChanged(string name) {
            if (name == "Brightness") {
                DowngradeAllChunksState(TerrainColumnState.InvalidVertices1, true);
            }
        }
    }
}

