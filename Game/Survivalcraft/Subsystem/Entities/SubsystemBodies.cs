using Engine;

using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Bodies")]
    public class SubsystemBodies : Subsystem, IUpdateable {

        public const float m_areaSize = 8f;

        static readonly Comparison<ComponentBody> s_bodyOrder =
            (first, second) => (first?.Entity?.Id ?? 0).CompareTo(second?.Entity?.Id ?? 0);

        readonly Stack<DynamicArray<ComponentBody>> m_raycastCandidates = new();
        long m_registrationVersion;
        internal long m_componentBodiesSnapshotVersion = -1;

        public DynamicArray<ComponentBody> m_componentBodies = [];

        public Dictionary<ComponentBody, Point2> m_areaByComponentBody = [];

        readonly Dictionary<Point2, DynamicArray<ComponentBody>> m_componentBodiesByArea = [];

        public Dictionary<ComponentBody, Point2>.KeyCollection Bodies => m_areaByComponentBody.Keys;

        public int AreaCount => m_componentBodiesByArea.Count;

        public ReadOnlyList<ComponentBody> GetBodiesInArea(Point2 area) =>
            m_componentBodiesByArea.TryGetValue(area, out DynamicArray<ComponentBody> bodies)
                ? new ReadOnlyList<ComponentBody>(bodies)
                : ReadOnlyList<ComponentBody>.Empty;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public void FindBodiesAroundPoint(Vector2 point, float radius, DynamicArray<ComponentBody> result) {
            Vector2 extent = new(radius);
            Point2 min = GetArea(point - extent);
            Point2 max = GetArea(point + extent);
            AddBodiesInAreas(min.X, min.Y, max.X, max.Y, result);
        }

        public void FindBodiesInArea(Vector2 corner1, Vector2 corner2, DynamicArray<ComponentBody> result) {
            // 身体按中心登记，查询只向外扩一桶。跨越更多桶的包围盒可能漏检。
            Point2 first = GetArea(corner1);
            Point2 second = GetArea(corner2);
            AddBodiesInAreas(
                Math.Min(first.X, second.X) - 1,
                Math.Min(first.Y, second.Y) - 1,
                Math.Max(first.X, second.X) + 1,
                Math.Max(first.Y, second.Y) + 1,
                result
            );
        }

        void AddBodiesInAreas(int minX, int minZ, int maxX, int maxZ, DynamicArray<ComponentBody> result) {
            for (int x = minX; x <= maxX; x++) {
                for (int z = minZ; z <= maxZ; z++) {
                    if (m_componentBodiesByArea.TryGetValue(new Point2(x, z), out DynamicArray<ComponentBody> areaBodies)) {
                        for (int index = 0; index < areaBodies.Count; index++) {
                            result.Add(areaBodies.Array[index]);
                        }
                    }
                }
            }
            SortBodies(result);
        }

        public BodyRaycastResult? Raycast(Vector3 start, Vector3 end, float inflateAmount, Func<ComponentBody, float, bool> action) {
            return Raycast(start, end, inflateAmount, null, action);
        }

        public BodyRaycastResult? Raycast(Vector3 start, Vector3 end, float inflateAmount, Func<ComponentBody, BoundingBox> boundingBoxProvider, Func<ComponentBody, float, bool> action) {
            float length = Vector3.Distance(start, end);
            Ray3 ray = new(start, length > 0f ? (end - start) / length : Vector3.UnitX);
            ComponentBody closestBody = null;
            float closestDistance = float.MaxValue;

            // 每次射线查询独占候选缓冲区，允许筛选回调发起新的射线查询。
            if (!m_raycastCandidates.TryPop(out DynamicArray<ComponentBody> candidates)) {
                candidates = [];
            }
            try {
                // 长对角线会扫描整个端点矩形，候选范围也取决于身体中心所在的桶。
                FindBodiesInArea(start.XZ, end.XZ, candidates);
                long registrationVersion = m_registrationVersion;
                for (int index = 0; index < candidates.Count; index++) {
                    ComponentBody body = candidates.Array[index];
                    if (body == null || body.IsRaycastTransparent || !IsRegistered(body, registrationVersion)) {
                        continue;
                    }
                    float? distance = null;
                    bool skipVanilla = false;
                    ModsManager.HookAction(
                        "BodyCountInRaycast",
                        loader => {
                            distance = loader.BodyCountInRaycast(body, ray, out bool skip);
                            skipVanilla |= skip;
                            return false;
                        }
                    );
                    if (!skipVanilla) {
                        BoundingBox boundingBox = boundingBoxProvider?.Invoke(body) ?? body.BoundingBox;
                        if (inflateAmount > 0f) {
                            boundingBox.Min -= new Vector3(inflateAmount);
                            boundingBox.Max += new Vector3(inflateAmount);
                        }
                        distance = ray.Intersection(boundingBox);
                    }
                    // 筛选与包围盒钩子可以同步移除实体。索引未变时省掉逐个查询。
                    if (closestBody != null && !IsRegistered(closestBody, registrationVersion)) {
                        closestBody = null;
                        closestDistance = float.MaxValue;
                    }
                    if (distance.HasValue
                        && distance.Value <= length
                        && distance.Value < closestDistance
                        && IsRegistered(body, registrationVersion)
                        && action(body, distance.Value)
                        && IsRegistered(body, registrationVersion)) {
                        closestDistance = distance.Value;
                        closestBody = body;
                    }
                }
                // 命中时再构造带模组数据字典的结果。
                return closestBody != null && IsRegistered(closestBody, registrationVersion)
                    ? new BodyRaycastResult { Ray = ray, Distance = closestDistance, ComponentBody = closestBody }
                    : null;
            }
            finally {
                candidates.Clear();
                m_raycastCandidates.Push(candidates);
            }
        }

        bool IsRegistered(ComponentBody body, long registrationVersion) =>
            m_registrationVersion == registrationVersion || m_areaByComponentBody.ContainsKey(body);

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentBody item in entity.FindComponents<ComponentBody>()) {
                AddBody(item);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentBody item in entity.FindComponents<ComponentBody>()) {
                RemoveBody(item);
            }
        }

        public SubsystemPlayers m_subsystemPlayers;

        public SubsystemTerrain m_subsystemTerrain;

        public virtual void Update(float dt) {
            if (m_componentBodiesSnapshotVersion != m_registrationVersion) {
                m_componentBodies.Clear();
                foreach (ComponentBody body in Bodies) {
                    m_componentBodies.Add(body);
                }
                SortBodies(m_componentBodies);
                m_componentBodiesSnapshotVersion = m_registrationVersion;
            }
            for (int i = 0; i < m_componentBodies.Count; i++) {
                UpdateBody(m_componentBodies.Array[i]);
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>();
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>();
        }

        public override void Dispose() {
            // 整个项目释放时不会按实体发送移除通知。
            foreach (ComponentBody body in Bodies) {
                body.PositionChanged -= ComponentBody_PositionChanged;
            }
            m_areaByComponentBody.Clear();
            m_componentBodiesByArea.Clear();
            m_componentBodies.Clear();
            m_raycastCandidates.Clear();
            m_registrationVersion++;
            m_componentBodiesSnapshotVersion = m_registrationVersion;
        }

        public static bool IsBodyInRange(Vector2 position, TerrainUpdater.UpdateLocation location) {
            float distance = Vector2.DistanceSquared(location.Center, position);
            float content = MathUtils.Sqr(GameRuntimeServices.Application.SimulationSettings.VisibilityRange);
            if (distance <= content) {
                return true;
            }
            return false;
        }

        public void AddBody(ComponentBody componentBody) {
            if (componentBody == null) {
                return;
            }
            if (m_areaByComponentBody.ContainsKey(componentBody)) {
                // 事件重放或实体替换回调可能重复通知，刷新区域即可避免重复索引。
                UpdateBody(componentBody);
                return;
            }
            Point2 area = GetArea(componentBody.Position.XZ);
            m_areaByComponentBody.Add(componentBody, area);
            AddToArea(componentBody, area);
            componentBody.PositionChanged += ComponentBody_PositionChanged;
            m_registrationVersion++;
        }

        public void RemoveBody(ComponentBody componentBody) {
            if (componentBody == null || !m_areaByComponentBody.TryGetValue(componentBody, out Point2 area)) {
                return;
            }
            m_areaByComponentBody.Remove(componentBody);
            RemoveFromArea(componentBody, area);
            componentBody.PositionChanged -= ComponentBody_PositionChanged;
            m_registrationVersion++;
        }

        public virtual void UpdateBody(ComponentBody componentBody) {
            // 更新快照或位置通知发出后，回调可能已移除这个身体。
            if (!m_areaByComponentBody.TryGetValue(componentBody, out Point2 previousArea)) {
                return;
            }
            Point2 area = GetArea(componentBody.Position.XZ);
            if (area == previousArea) {
                return;
            }
            DynamicArray<ComponentBody> emptied = RemoveFromArea(componentBody, previousArea);
            AddToArea(componentBody, area, emptied);
            m_areaByComponentBody[componentBody] = area;
        }

        void AddToArea(ComponentBody body, Point2 area, DynamicArray<ComponentBody> emptied = null) {
            if (!m_componentBodiesByArea.TryGetValue(area, out DynamicArray<ComponentBody> areaBodies)) {
                areaBodies = emptied ?? [];
                m_componentBodiesByArea.Add(area, areaBodies);
            }
            areaBodies.Add(body);
        }

        DynamicArray<ComponentBody> RemoveFromArea(ComponentBody body, Point2 area) {
            if (!m_componentBodiesByArea.TryGetValue(area, out DynamicArray<ComponentBody> areaBodies)) {
                return null;
            }
            areaBodies.Remove(body);
            if (areaBodies.Count > 0) {
                return null;
            }

            m_componentBodiesByArea.Remove(area);
            return areaBodies;
        }

        public void ComponentBody_PositionChanged(ComponentFrame componentFrame) {
            UpdateBody((ComponentBody)componentFrame);
        }

        static Point2 GetArea(Vector2 position) =>
            new((int)MathF.Floor(position.X / m_areaSize), (int)MathF.Floor(position.Y / m_areaSize));

        static void SortBodies(DynamicArray<ComponentBody> bodies) {
            if (bodies.Count > 1) {
                bodies.Array.AsSpan(0, bodies.Count).Sort(s_bodyOrder);
            }
        }

        public void FindBodyByCreatureID(int CreatureId, Action<ComponentBody> action, Action fail = null) {
            if (!Project.FindEntity(CreatureId, e => {
                ComponentBody body = e.FindComponent<ComponentBody>();
                if (body != null) {
                    action?.Invoke(body);
                }
                else {
                    fail?.Invoke();
                }
            })) {
                fail?.Invoke();
            }
        }
    }
}
