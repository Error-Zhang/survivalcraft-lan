using Engine;

namespace Game {
    public partial class TerrainUpdater : IDisposable {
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

        readonly AutoResetEvent m_updateEvent = new(true);

        public object m_updateParametersLock = new();

        public UpdateParameters m_updateParameters;

        public UpdateParameters m_threadUpdateParameters;

        public int m_lastSkylightValue;

        public int m_synchronousUpdateFrame;

        public static int ChunkUpdates;

        public static int SlowTerrainUpdate;

        public static bool LogTerrainUpdateStats = false;

        public AutoResetEvent UpdateEvent => m_updateEvent;

        public event Action<TerrainColumn> ChunkInitialized;

        public TerrainUpdater(SubsystemTerrain subsystemTerrain) {
            m_workerWake = [m_workerStop, m_pauseEvent];
            m_workerTurn = [m_workerStop, m_updateEvent];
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

        public virtual void RequestSynchronousUpdate() {
            m_synchronousUpdateFrame = Time.FrameIndex;
        }

        public virtual void Update() {
            if (m_workerStopped) {
                return;
            }
            if (m_subsystemSky.SkyLightValue != m_lastSkylightValue) {
                m_lastSkylightValue = m_subsystemSky.SkyLightValue;
                DowngradeAllChunksState(TerrainColumnState.InvalidLight, false);
            }
            int num = (int)MathF.Round(TemperatureCurve.Sample(m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfYear));
            int num2 = (int)MathF.Round(HumidityCurve.Sample(m_subsystemGameInfo.WorldSettings.EnvironmentRules.TimeOfYear));
            if (num != m_terrain.SeasonTemperature
                || num2 != m_terrain.SeasonHumidity) {
                m_terrain.SeasonTemperature = num;
                m_terrain.SeasonHumidity = num2;
                DowngradeAllChunksState(TerrainColumnState.InvalidVertices1, false);
            }
            if (!m_subsystemTerrain.RuntimeServices.SimulationSettings.MultithreadedTerrainUpdate
                || !GameManager.IsProjectAutoUpdateEnabled) {
                StopUpdateThread();
                if (m_updateEvent.WaitOne(0)) {
                    try {
                        double realTime = Time.RealTime;
                        int steps = 0;
                        while (!SynchronousUpdateFunction()
                            && (GameManager.IsProjectAutoUpdateEnabled ? Time.RealTime - realTime < 0.01f : ++steps < 8)) { }
                    }
                    finally {
                        m_updateEvent.Set();
                    }
                }
            }
            else {
                StartUpdateThread();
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
            ObjectDisposedException.ThrowIf(m_workerStopped, this);
            StopUpdateThread();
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
            float visibilityRange = m_subsystemSky.VisibilityRange;
            SetUpdateLocation(camera.GameWidget.PlayerData.PlayerIndex, camera.ViewPosition, visibilityRange, 64f);
            if (m_synchronousUpdateFrame == Time.FrameIndex && GetVisibleSectionMask(camera.ViewPosition.Y, visibilityRange) != 0) {
                List<TerrainColumn> list = DetermineSynchronousUpdateChunks(camera.ViewPosition, camera.ViewDirection);
                if (list.Count > 0) {
                    m_updateEvent.WaitOne();
                    try {
                        SendReceiveChunkStates();
                        SendReceiveChunkStatesThread();
                        foreach (TerrainColumn item in list) {
                            while (item.ThreadState < TerrainColumnState.Valid) {
                                TerrainColumnState previousState = item.ThreadState;
                                UpdateRequestedChunkSingleStep(item, m_subsystemSky.SkyLightValue);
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
                            chunkAtCoords.Geometry?.InvalidateContents();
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
                        terrainChunk.Geometry?.InvalidateContents();
                    }
                }
                terrainChunk.WasDowngraded = true;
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
            foreach (TerrainColumn column in m_threadUpdateParameters.Chunks) {
                ExchangeThreadColumnState(column);
            }
        }

        public virtual bool SynchronousUpdateFunction() {
            TerrainColumn terrainChunk;
            TerrainColumnState desiredState;
            if (GetType() == typeof(TerrainUpdater)) {
                terrainChunk = ScheduleTerrainUpdate(out desiredState);
            }
            else {
                lock (m_updateParametersLock) {
                    m_threadUpdateParameters = m_updateParameters;
                    SendReceiveChunkStatesThread();
                }
                terrainChunk = FindBestChunkToUpdate(out desiredState);
            }
            if (terrainChunk != null) {
                double realTime = Time.RealTime;
                int steps = 0;
                do {
                    UpdateRequestedChunkSingleStep(terrainChunk, m_subsystemSky.SkyLightValue);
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
            if (m_activeSchedulingLocations.Length < locations.Count) {
                Array.Resize(ref m_activeSchedulingLocations, Math.Max(locations.Count, m_activeSchedulingLocations.Length * 2));
            }
            m_activeSchedulingLocationCount = 0;
            foreach (UpdateLocation location in locations) {
                SchedulingLocation schedulingLocation = new(in location);
                if (schedulingLocation.HasContent) {
                    m_activeSchedulingLocations[m_activeSchedulingLocationCount++] = schedulingLocation;
                }
            }
            float nearestDistanceSquared = float.MaxValue;
            TerrainColumn nearest = null;
            desiredState = TerrainColumnState.NotLoaded;
            bool client = NetworkManager.IsClientRunning;
            foreach (TerrainColumn column in m_threadUpdateParameters.Chunks) {
                if (column.ThreadState >= TerrainColumnState.Valid
                    || (client && column.ThreadState == TerrainColumnState.NotLoaded)) {
                    continue;
                }
                foreach (ref readonly SchedulingLocation location in m_activeSchedulingLocations.AsSpan(0, m_activeSchedulingLocationCount)) {
                    float distanceSquared = Vector2.DistanceSquared(location.Center, column.Center);
                    if (distanceSquared >= nearestDistanceSquared) {
                        continue;
                    }
                    if (location.HasGeometry && distanceSquared <= location.VisibilityDistanceSquared) {
                        desiredState = TerrainColumnState.Valid;
                    }
                    else if (column.ThreadState < TerrainColumnState.InvalidVertices1
                        && distanceSquared <= location.ContentDistanceSquared) {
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

        public virtual void UpdateChunkSingleStep(TerrainColumn chunk, int skylightValue) {
            if (chunk.ThreadState <= TerrainColumnState.InvalidContents4) {
                AdvanceTerrainContents(chunk);
                return;
            }

            switch (chunk.ThreadState) {
                case TerrainColumnState.InvalidLight:
                    AdvanceSunlight(chunk, skylightValue);
                    break;
                case TerrainColumnState.InvalidPropagatedLight:
                    AdvancePropagatedLight(chunk, skylightValue);
                    break;
                case TerrainColumnState.InvalidVertices1:
                    AdvanceGeometry(chunk, skylightValue, publish: false);
                    break;
                case TerrainColumnState.InvalidVertices2:
                    AdvanceGeometry(chunk, skylightValue, publish: true);
                    break;
            }
        }

        bool AdvanceNeighborBefore(TerrainColumn column, TerrainColumnState requiredState, int skylightValue) {
            for (int dx = -1; dx <= 1; dx++) {
                for (int dz = -1; dz <= 1; dz++) {
                    TerrainColumn neighbor = m_terrain.GetColumnAtCoords(column.Coords.X + dx, column.Coords.Y + dz);
                    if (neighbor != null && neighbor.ThreadState < requiredState
                        && (!m_advancingRequestedColumn || neighbor.RequestedSectionMask != 0)) {
                        UpdateChunkSingleStep(neighbor, skylightValue);
                        return true;
                    }
                }
            }
            return false;
        }

        public virtual void SettingsManager_SettingChanged(string name) {
            if (!m_workerStopped && name == "Brightness") {
                DowngradeAllChunksState(TerrainColumnState.InvalidVertices1, true);
            }
        }
    }
}

