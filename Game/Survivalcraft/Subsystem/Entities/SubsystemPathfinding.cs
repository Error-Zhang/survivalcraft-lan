using Engine;
using Engine.Algorithms;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Pathfinding")]
    public class SubsystemPathfinding : Subsystem {
        public class Request {
            public Vector3 Start;

            public Vector3 End;

            public float MinDistance;

            public Vector3 BoxSize;

            public bool IgnoreDoors;

            public int MaxPositionsToCheck;

            public PathfindingResult PathfindingResult;
        }

        public class World : IAStarWorld<Vector3> {
            public SubsystemTerrain SubsystemTerrain;

            public Request Request;
            internal CancellationToken StopToken;

            public float Cost(Vector3 p1, Vector3 p2) => 0.999f - 0.1f * Vector3.Dot(Vector3.Normalize(p2 - p1), Vector3.Normalize(Request.End - p1));

            public void Neighbors(Vector3 p, DynamicArray<Vector3> neighbors) {
                StopToken.ThrowIfCancellationRequested();
                neighbors.Count = 0;
                AddNeighbor(neighbors, p, 1, 0);
                AddNeighbor(neighbors, p, -1, 0);
                AddNeighbor(neighbors, p, 0, -1);
                AddNeighbor(neighbors, p, 0, 1);
                AddNeighbor(neighbors, p, -1, -1);
                AddNeighbor(neighbors, p, 1, -1);
                AddNeighbor(neighbors, p, 1, 1);
                AddNeighbor(neighbors, p, -1, 1);
            }

            public float Heuristic(Vector3 p1, Vector3 p2) {
                float num = MathF.Abs(p1.X - p2.X);
                float num2 = MathF.Abs(p1.Z - p2.Z);
                if (num > num2) {
                    return 1.41f * num2 + 1f * (num - num2);
                }
                return 1.41f * num + 1f * (num2 - num);
            }

            public bool IsGoal(Vector3 p) => Vector3.DistanceSquared(p, Request.End) <= Request.MinDistance * Request.MinDistance;

            public void AddNeighbor(DynamicArray<Vector3> neighbors, Vector3 p, int dx, int dz) {
                float y = p.Y;
                float num = p.Y;
                int num2 = Terrain.ToCell(p.X) + dx;
                int num3 = Terrain.ToCell(p.Y);
                int num4 = Terrain.ToCell(p.Z) + dz;
                if (!TryGetPathCell(new Point3(num2, num3, num4), out long cellValue)) {
                    return;
                }
                int num5 = Terrain.ExtractContents(cellValue);
                var blocks = SubsystemTerrain.RuntimeServices.BlockRegistry.Blocks;
                Block block = blocks[num5];
                if (block.ShouldAvoid(cellValue)) {
                    return;
                }
                if (block.IsCollidable_(cellValue)
                    && (!Request.IgnoreDoors || (!(block is DoorBlock) && !(block is TrapdoorBlock)))) {
                    float blockWalkingHeight = GetBlockWalkingHeight(block, cellValue);
                    if (blockWalkingHeight > 0.5f
                        && (block.Properties.Physics.NoAutoJump || block.Properties.Physics.NoSmoothRise)) {
                        return;
                    }
                    y = num3 + blockWalkingHeight;
                    num = num3 + blockWalkingHeight;
                }
                else {
                    bool flag = false;
                    for (int num6 = -1; num6 >= -4; num6--) {
                        if (!TryGetPathCell(new Point3(num2, num3 + num6, num4), out long cellValue2)) {
                            return;
                        }
                        int num7 = Terrain.ExtractContents(cellValue2);
                        Block block2 = blocks[num7];
                        if (block2.ShouldAvoid(cellValue2)) {
                            return;
                        }
                        if (block2.IsCollidable_(cellValue2)) {
                            y = num3 + num6 + 1;
                            flag = true;
                            break;
                        }
                    }
                    if (!flag) {
                        return;
                    }
                }
                int num8 = dx == 0 || dz == 0 ? 2 : 3;
                Vector3 vector = new(p.X, num + 0.01f, p.Z);
                Vector3 v = new(num2 + 0.5f, num + 0.01f, num4 + 0.5f);
                Vector3 v2 = 1f / num8 * (v - vector);
                for (int i = 1; i <= num8; i++) {
                    Vector3 v3 = vector + i * v2;
                    BoundingBox box = new(
                        v3 - new Vector3(Request.BoxSize.X / 2f + 0.01f, 0f, Request.BoxSize.Z / 2f + 0.01f),
                        v3 + new Vector3(Request.BoxSize.X / 2f - 0.01f, Request.BoxSize.Y, Request.BoxSize.Z / 2f - 0.01f)
                    );
                    if (IsBlocked(box)) {
                        return;
                    }
                }
                neighbors.Add(new Vector3(num2 + 0.5f, y, num4 + 0.5f));
            }

            bool TryGetPathCell(Point3 cell, out long value) {
                if (SubsystemTerrain.TerrainUpdater is TerrainUpdater updater) {
                    return updater.TryGetResidentCell(cell, out value);
                }
                value = SubsystemTerrain.Terrain.GetCellValue(cell.X, cell.Y, cell.Z);
                return true;
            }

            public float GetBlockWalkingHeight(Block block, long value) {
                if (block is DoorBlock
                    || block is FenceGateBlock) {
                    return 0f;
                }
                float num = 0f;
                BoundingBox[] customCollisionBoxes = block.GetCustomCollisionBoxes(SubsystemTerrain, value);
                for (int i = 0; i < customCollisionBoxes.Length; i++) {
                    BoundingBox boundingBox = customCollisionBoxes[i];
                    num = MathUtils.Max(num, boundingBox.Max.Y);
                }
                return num;
            }

            public bool IsBlocked(BoundingBox box) {
                TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
                if (updater?.AreCollisionSectionsLoaded(box) == false) {
                    return true;
                }
                int num = Terrain.ToCell(box.Min.X);
                int num2 = MathUtils.Max(Terrain.ToCell(box.Min.Y), 0);
                int num3 = Terrain.ToCell(box.Min.Z);
                int num4 = Terrain.ToCell(box.Max.X);
                int num5 = MathUtils.Min(Terrain.ToCell(box.Max.Y), 255);
                int num6 = Terrain.ToCell(box.Max.Z);
                if (num2 > num5) {
                    return false;
                }
                for (int i = num; i <= num4; i++) {
                    for (int j = num3; j <= num6; j++) {
                        TerrainColumn chunkAtCell = SubsystemTerrain.Terrain.GetColumnAtCell(i, j);
                        if (chunkAtCell == null) {
                            if (updater != null) {
                                return true;
                            }
                            continue;
                        }
                        int num7 = TerrainColumn.CalculateCellIndex(i & 0xF, num2, j & 0xF);
                        int num8 = num2;
                        while (num8 <= num5) {
                            long cellValueFast = chunkAtCell.GetCellValueFast(num7);
                            int num9 = Terrain.ExtractContents(cellValueFast);
                            if (num9 != BuiltInBlocks.Air) {
                                Block block = SubsystemTerrain.RuntimeServices.BlockRegistry.Blocks[num9];
                                if (block.ShouldAvoid(cellValueFast)) {
                                    return true;
                                }
                                if (block.IsCollidable_(cellValueFast)) {
                                    Vector3 v = new(i, num8, j);
                                    BoundingBox[] customCollisionBoxes = block.GetCustomCollisionBoxes(SubsystemTerrain, cellValueFast);
                                    for (int k = 0; k < customCollisionBoxes.Length; k++) {
                                        BoundingBox boundingBox = customCollisionBoxes[k];
                                        if (box.Intersection(new BoundingBox(v + boundingBox.Min, v + boundingBox.Max))) {
                                            return true;
                                        }
                                    }
                                }
                            }
                            num8++;
                            num7++;
                        }
                    }
                }
                return false;
            }
        }

        public SubsystemTerrain m_subsystemTerrain;

        const int MaxQueuedRequests = 10;
        readonly Queue<Request> m_requests = new();
        readonly object m_searchLock = new();
        readonly CancellationTokenSource m_stop = new();
        bool m_stopped;
        bool m_stopDisposed;
        bool m_workerScheduled;
        World m_searchWorld;
        AStar<Vector3> m_search;

        public void QueuePathSearch(Vector3 start,
            Vector3 end,
            float minDistance,
            Vector3 boxSize,
            bool ignoreDoors,
            int maxPositionsToCheck,
            PathfindingResult result) {
            ArgumentNullException.ThrowIfNull(result);
            lock (m_requests) {
                if (!result.TryBegin()) {
                    return;
                }
                if (m_stopped || m_search == null || m_requests.Count >= MaxQueuedRequests) {
                    result.Complete(PathfindingResult.SearchStatus.Declined);
                    return;
                }
                m_requests.Enqueue(new Request {
                    Start = start,
                    End = end,
                    MinDistance = minDistance,
                    BoxSize = boxSize,
                    IgnoreDoors = ignoreDoors,
                    MaxPositionsToCheck = maxPositionsToCheck,
                    PathfindingResult = result
                });
                if (!m_workerScheduled) {
                    m_workerScheduled = true;
                    CancellationToken stopToken = m_stop.Token;
                    _ = Task.Run(() => ProcessRequestsAsync(stopToken));
                }
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            lock (m_requests) {
                ObjectDisposedException.ThrowIf(m_stopped, this);
                if (m_search != null) {
                    return;
                }
                m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
                m_searchWorld = new World { SubsystemTerrain = m_subsystemTerrain, StopToken = m_stop.Token };
                m_search = new AStar<Vector3>(m_searchWorld);
            }
        }

        internal void StopWorker() {
            if (Monitor.IsEntered(m_searchLock)) {
                throw new InvalidOperationException("寻路线程不能等待自身退出。");
            }
            lock (m_requests) {
                if (!m_stopped) {
                    m_stopped = true;
                    m_stop.Cancel();
                    while (m_requests.TryDequeue(out Request request)) {
                        request.PathfindingResult.Complete(PathfindingResult.SearchStatus.Cancelled);
                    }
                }
            }

            // 已停止接收请求。取得搜索锁表示正在访问地形的计算也已退出。
            lock (m_searchLock) {
            }
        }

        public override void StopBackgroundWork() => StopWorker();

        public override void Dispose() {
            StopWorker();
            lock (m_searchLock) {
                if (!m_stopDisposed) {
                    m_stop.Dispose();
                    m_stopDisposed = true;
                }
            }
        }

        async Task ProcessRequestsAsync(CancellationToken stopToken) {
            while (ProcessNextRequest()) {
                await Task.Delay(250, stopToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }

        bool ProcessNextRequest() {
            Exception error = null;
            lock (m_searchLock) {
                Request request;
                lock (m_requests) {
                    if (m_stopped || !m_requests.TryDequeue(out request)) {
                        m_workerScheduled = false;
                        return false;
                    }
                }

                PathfindingResult result = request.PathfindingResult;
                try {
                    m_searchWorld.Request = request;
                    m_search.FindPath(request.Start, request.End, request.MaxPositionsToCheck, result.Path);
                    SmoothPath(result.Path, request.BoxSize, m_searchWorld.StopToken);
                }
                catch (Exception exception) {
                    error = exception;
                }
                finally {
                    m_searchWorld.Request = null;
                }

                lock (m_requests) {
                    if (m_stopped) {
                        result.Complete(PathfindingResult.SearchStatus.Cancelled);
                        error = null;
                    }
                    else if (error != null) {
                        result.Complete(PathfindingResult.SearchStatus.Failed, error: error);
                    }
                    else {
                        result.Complete(PathfindingResult.SearchStatus.Succeeded, m_search.PathCost, m_search.PositionsChecked);
                    }
                }
            }
            if (error != null) {
                Log.Warning(error);
            }
            return true;
        }

        public void SmoothPath(DynamicArray<Vector3> path, Vector3 boxSize) => SmoothPath(path, boxSize, CancellationToken.None);

        void SmoothPath(DynamicArray<Vector3> path, Vector3 boxSize, CancellationToken stopToken) {
            for (int num = path.Count - 2; num > 0; num--) {
                stopToken.ThrowIfCancellationRequested();
                if (IsPassable(path.Array[num + 1], path.Array[num - 1], boxSize)) {
                    path.RemoveAt(num);
                }
            }
        }

        public bool IsPassable(Vector3 p1, Vector3 p2, Vector3 boxSize) {
            Vector3 vector = new(p1.X, p1.Y + 0.5f, p1.Z);
            Vector3 vector2 = new(p2.X, p2.Y + 0.5f, p2.Z);
            Vector3 v = (0.5f * boxSize.X + 0.1f) * Vector3.Normalize(Vector3.Cross(Vector3.UnitY, vector2 - vector));
            Vector3 supportStart = vector - Vector3.UnitY;
            Vector3 supportEnd = vector2 - Vector3.UnitY;
            return IsSmoothingRayClear(vector, vector2, true, IsSmoothingObstacle)
                && IsSmoothingRayClear(vector - v, vector2 - v, true, IsSmoothingObstacle)
                && IsSmoothingRayClear(vector + v, vector2 + v, true, IsSmoothingObstacle)
                && IsSmoothingRayClear(supportStart, supportEnd, false, IsSmoothingUnsupported)
                && IsSmoothingRayClear(supportStart - v, supportEnd - v, false, IsSmoothingUnsupported)
                && IsSmoothingRayClear(supportStart + v, supportEnd + v, false, IsSmoothingUnsupported);
        }

        bool IsSmoothingRayClear(Vector3 start, Vector3 end, bool skipAirBlocks, Func<long, float, bool> predicate) {
            // 射线经过缺失分段时保留原路径点，等地形可查询时才允许抄近路。
            return m_subsystemTerrain.TryRaycast(start, end, false, skipAirBlocks, predicate, out TerrainRaycastResult? hit)
                && !hit.HasValue;
        }

        bool IsSmoothingObstacle(long value, float _) {
            Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
            return block.ShouldAvoid(value) || block.IsCollidable_(value);
        }

        bool IsSmoothingUnsupported(long value, float _) {
            Block block = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
            return block.ShouldAvoid(value) || !block.IsCollidable_(value);
        }
    }
}
