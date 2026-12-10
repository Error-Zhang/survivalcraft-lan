using Engine;
using GameEntitySystem;
using TemplatesDatabase;
using System.Collections.ObjectModel;

namespace Game {
    [SubsystemTemplate("CreatureSpawn")]
    public class SubsystemCreatureSpawn : Subsystem, IUpdateable {
        const int SpawnSearchRadius = 29;

        public class CreatureType {
            public string Name;

            public SpawnLocationType SpawnLocationType;

            public bool RandomSpawn;

            public bool ConstantSpawn;

            public Func<CreatureType, Point3, float> SpawnSuitabilityFunction;

            public Func<CreatureType, Point3, int> SpawnFunction;

            public CreatureType() { }

            // 要实现类似 StandardCreatureSpawnRule 的从 XML 读取生成规则的类，需要具体实现此方法
            // ReSharper disable UnusedParameter.Local
            public CreatureType(SubsystemCreatureSpawn subsystem, ValuesDictionary valuesDictionary) {}
            // ReSharper restore UnusedParameter.Local

            public CreatureType(string name, SpawnLocationType spawnLocationType, bool randomSpawn, bool constantSpawn) {
                Name = name;
                SpawnLocationType = spawnLocationType;
                RandomSpawn = randomSpawn;
                ConstantSpawn = constantSpawn;
            }

            public override string ToString() => Name;
        }

        public SubsystemGameInfo m_subsystemGameInfo;
        public SubsystemSpawn m_subsystemSpawn;
        public SubsystemTerrain m_subsystemTerrain;
        public SubsystemTime m_subsystemTime;
        public SubsystemSky m_subsystemSky;
        public SubsystemSeasons m_subsystemSeasons;
        public SubsystemBodies m_subsystemBodies;
        public SubsystemGameWidgets m_subsystemViews;

        public Random m_random = new();
        readonly List<CreatureType> m_creatureTypes = [];
        readonly ReadOnlyCollection<CreatureType> m_creatureTypesView;
        readonly Dictionary<ComponentCreature, bool> m_creatures = [];
        public DynamicArray<ComponentBody> m_componentBodies = [];
        readonly List<SpawnChunk> m_newSpawnChunks = [];
        readonly List<SpawnChunk> m_spawnChunks = [];

        public static SpawnLocationType[] m_spawnLocations = Enum.GetValues<SpawnLocationType>();
        public static int m_totalLimit = 26;
        public static int m_areaLimit = 3;
        public static int m_areaRadius = 16;
        public static int m_totalLimitConstant = 6;
        public static int m_totalLimitConstantChallenging = 12;
        public static int m_areaLimitConstant = 4;
        public static int m_areaRadiusConstant = 42;
        public const float m_populationReductionConstant = 0.25f;

        static readonly Dictionary<string, Type> s_creatureSpawnRules = new(StringComparer.Ordinal);

        public IReadOnlyList<CreatureType> CreatureTypes => m_creatureTypesView;

        public IReadOnlyCollection<ComponentCreature> Creatures => m_creatures.Keys;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public SubsystemCreatureSpawn() {
            m_creatureTypesView = m_creatureTypes.AsReadOnly();
        }

        public virtual void Update(float dt) {
            if (NetworkManager.IsClientRunning) {
                return;
            }

            if (m_subsystemGameInfo.WorldSettings.EnvironmentRules.EnvironmentBehaviorMode == EnvironmentBehaviorMode.Living) {
                if (m_newSpawnChunks.Count > 0) {
                    m_newSpawnChunks.RandomShuffle(max => m_random.Int(0, max - 1));
                    foreach (SpawnChunk newSpawnChunk in m_newSpawnChunks) {
                        SpawnChunkCreatures(newSpawnChunk, 10, false);
                    }
                    m_newSpawnChunks.Clear();
                }
                if (m_spawnChunks.Count > 0) {
                    m_spawnChunks.RandomShuffle(max => m_random.Int(0, max - 1));
                    foreach (SpawnChunk spawnChunk in m_spawnChunks) {
                        SpawnChunkCreatures(spawnChunk, 2, true);
                    }
                    m_spawnChunks.Clear();
                }
                float num = m_subsystemSeasons.Season == Season.Winter ? 120f : 60f;
                if (m_subsystemTime.PeriodicGameTimeEvent(num, 2.0)) {
                    SpawnRandomCreature();
                }
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemSpawn = Project.FindSubsystem<SubsystemSpawn>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemSeasons = Project.FindSubsystem<SubsystemSeasons>(true);
            m_subsystemBodies = Project.FindSubsystem<SubsystemBodies>(true);
            m_subsystemViews = Project.FindSubsystem<SubsystemGameWidgets>(true);
            InitializeCreatureTypesFromDatabase(valuesDictionary.GetValue<ValuesDictionary>("CreatureSpawnRules", null));
            InitializeCreatureTypes();
            m_subsystemSpawn.SpawningChunk += delegate (SpawnChunk chunk) {
                QueueSpawnChunk(chunk);
                if (!chunk.IsSpawned) {
                    QueueNewSpawnChunk(chunk);
                }
            };
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentCreature item in entity.FindComponents<ComponentCreature>()) {
                RegisterCreature(item);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentCreature item in entity.FindComponents<ComponentCreature>()) {
                UnregisterCreature(item);
            }
        }

        public void RegisterCreatureType(CreatureType creatureType) {
            ArgumentNullException.ThrowIfNull(creatureType);
            m_creatureTypes.Add(creatureType);
        }

        public void RegisterCreature(ComponentCreature creature) {
            ArgumentNullException.ThrowIfNull(creature);
            m_creatures[creature] = true;
        }

        public void UnregisterCreature(ComponentCreature creature) {
            ArgumentNullException.ThrowIfNull(creature);
            m_creatures.Remove(creature);
        }

        void QueueSpawnChunk(SpawnChunk chunk) {
            ArgumentNullException.ThrowIfNull(chunk);
            m_spawnChunks.Add(chunk);
        }

        void QueueNewSpawnChunk(SpawnChunk chunk) {
            ArgumentNullException.ThrowIfNull(chunk);
            m_newSpawnChunks.Add(chunk);
        }

        public virtual void InitializeCreatureTypes() {
            foreach (CreatureType creatureType in YamlCreatureSpawnRules.Load(this)) {
                RegisterCreatureType(creatureType);
            }
            ModsManager.HookAction(
                "InitializeCreatureTypes",
                modLoader => {
                    modLoader.InitializeCreatureTypes(this);
                    return false;
                }
            );
        }

        public virtual void InitializeCreatureTypesFromDatabase(ValuesDictionary valuesDictionary) {
            if (valuesDictionary == null) {
                return;
            }
            foreach (object value in valuesDictionary.Values) {
                if (value is ValuesDictionary valuesDictionary1) {
                    string ruleTypeName = valuesDictionary1.GetValue<string>("Class", null);
                    if (string.IsNullOrEmpty(ruleTypeName)) {
                        continue;
                    }
                    if (TryGetCreatureSpawnRule(ruleTypeName, out Type ruleType)) {
                        try {
                            CreatureType rule = ResourceBindings.CreatureRuleFactories.TryGetValue(ruleType, out var factory)
                                ? factory(this, valuesDictionary1)
                                : (CreatureType)Activator.CreateInstance(ruleType, this, valuesDictionary1);
                            RegisterCreatureType(rule);
                        }
                        catch (Exception e) {
                            Log.Error($"An error occurred while initializing creature types from database. Reason: {e.Message}");
                        }
                    }
                }
            }
        }

        internal static bool RegisterCreatureSpawnRule(string name, Type ruleType) {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(ruleType);
            return s_creatureSpawnRules.TryAdd(name, ruleType);
        }

        internal static bool TryGetCreatureSpawnRule(string name, out Type ruleType) =>
            s_creatureSpawnRules.TryGetValue(name, out ruleType);

        public virtual void SpawnRandomCreature() {
            if (CountCreatures(false) < m_totalLimit) {
                if (GameRuntimeServices.IsHeadless) {
                    foreach (Vector3 position in m_subsystemSpawn.GetActivityPositions()) {
                        if (!TrySpawnRandomCreature(position, null)) {
                            break;
                        }
                    }
                    return;
                }
                foreach (GameWidget gameWidget in m_subsystemViews.GameWidgets) {
                    Camera camera = gameWidget.ActiveCamera;
                    if (!TrySpawnRandomCreature(camera.ViewPosition, camera)) {
                        break;
                    }
                }
            }
        }

        bool TrySpawnRandomCreature(Vector3 position, Camera camera) {
            Vector2 v = position.XZ;
            if (CountCreaturesInArea(v - new Vector2(68f), v + new Vector2(68f), false) >= 52) {
                return false;
            }
            SpawnLocationType spawnLocationType = GetRandomSpawnLocationType();
            Point3? spawnPoint = camera != null ? GetRandomSpawnPoint(camera, spawnLocationType) : GetRandomSpawnPoint(position, spawnLocationType);
            if (spawnPoint.HasValue) {
                Vector2 c2 = new Vector2(spawnPoint.Value.X, spawnPoint.Value.Z) - new Vector2(16f);
                Vector2 c3 = new Vector2(spawnPoint.Value.X, spawnPoint.Value.Z) + new Vector2(16f);
                if (CountCreaturesInArea(c2, c3, false) >= 3) {
                    return false;
                }
                IEnumerable<CreatureType> source = m_creatureTypes.Where(c => c.SpawnLocationType == spawnLocationType && c.RandomSpawn);
                IEnumerable<CreatureType> creatureTypes = source as CreatureType[] ?? source.ToArray();
                IEnumerable<float> items = creatureTypes.Select(c => CalculateSpawnSuitability(c, spawnPoint.Value));
                int randomWeightedItem = GetRandomWeightedItem(items);
                if (randomWeightedItem >= 0) {
                    CreatureType creatureType = creatureTypes.ElementAt(randomWeightedItem);
                    creatureType.SpawnFunction(creatureType, spawnPoint.Value);
                }
            }
            return true;
        }

        public virtual void SpawnChunkCreatures(SpawnChunk chunk, int maxAttempts, bool constantSpawn) {
            int num = constantSpawn
                ? m_subsystemGameInfo.WorldSettings.Rules.GameMode >= GameMode.Challenging ? m_totalLimitConstantChallenging : m_totalLimitConstant
                : m_totalLimit;
            int num2 = constantSpawn ? m_areaLimitConstant : m_areaLimit;
            float v = constantSpawn ? m_areaRadiusConstant : m_areaRadius;
            int num3 = CountCreatures(constantSpawn);
            long originX = (long)chunk.Point.X * TerrainColumn.Size;
            long originZ = (long)chunk.Point.Y * TerrainColumn.Size;
            Vector2 c2 = new Vector2(originX, originZ) - new Vector2(v);
            Vector2 c3 = new Vector2(originX + TerrainColumn.Size, originZ + TerrainColumn.Size) + new Vector2(v);
            int num4 = CountCreaturesInArea(c2, c3, constantSpawn);
            for (int i = 0; i < maxAttempts; i++) {
                if (num3 >= num) {
                    break;
                }
                if (num4 >= num2) {
                    break;
                }
                SpawnLocationType spawnLocationType = GetRandomSpawnLocationType();
                Point3? spawnPoint = GetRandomChunkSpawnPoint(chunk, spawnLocationType);
                if (spawnPoint.HasValue) {
                    IEnumerable<CreatureType> source = m_creatureTypes.Where(c => c.SpawnLocationType == spawnLocationType
                        && c.ConstantSpawn == constantSpawn
                    );
                    IEnumerable<CreatureType> creatureTypes = source as CreatureType[] ?? source.ToArray();
                    IEnumerable<float> items = creatureTypes.Select(c => CalculateSpawnSuitability(c, spawnPoint.Value));
                    int randomWeightedItem = GetRandomWeightedItem(items);
                    if (randomWeightedItem >= 0) {
                        CreatureType creatureType = creatureTypes.ElementAt(randomWeightedItem);
                        int num5 = creatureType.SpawnFunction(creatureType, spawnPoint.Value);
                        num3 += num5;
                        num4 += num5;
                    }
                }
            }
        }

        public virtual List<Entity> SpawnCreatures(CreatureType creatureType, string templateName, Point3 point, int count) {
            List<Entity> list = new();
            int num = 0;
            while (count > 0
                && num < 50) {
                Point3 spawnPoint = point;
                if (num > 0) {
                    long x = (long)point.X + m_random.Int(-8, 8);
                    long y = (long)point.Y + m_random.Int(-4, 8);
                    long z = (long)point.Z + m_random.Int(-8, 8);
                    if (!TryCreateSpawnPoint(x, y, z, out spawnPoint)) {
                        num++;
                        continue;
                    }
                }
                Point3? point2 = ProcessSpawnPoint(spawnPoint, creatureType.SpawnLocationType);
                if (point2.HasValue
                    && CalculateSpawnSuitability(creatureType, point2.Value) > 0f) {
                    Vector3 position = new(
                        point2.Value.X + m_random.Float(0.4f, 0.6f),
                        point2.Value.Y + 1.1f,
                        point2.Value.Z + m_random.Float(0.4f, 0.6f)
                    );
                    Entity entity = SpawnCreature(templateName, position, creatureType.ConstantSpawn);
                    if (entity != null) {
                        list.Add(entity);
                        count--;
                    }
                }
                num++;
            }
            return list;
        }

        public virtual Entity SpawnCreature(string templateName, Vector3 position, bool constantSpawn) {
            if (NetworkManager.IsClientRunning) {
                return null;
            }

            try {
                Entity entity = DatabaseManager.CreateEntity(Project, templateName, true);
                entity.FindComponent<ComponentBody>(true).Position = position;
                entity.FindComponent<ComponentBody>(true).Rotation = Quaternion.CreateFromAxisAngle(
                    Vector3.UnitY,
                    m_random.Float(0f, (float)Math.PI * 2f)
                );
                entity.FindComponent<ComponentCreature>(true).ConstantSpawn = constantSpawn;
                Project.AddEntity(entity);
                return entity;
            }
            catch (Exception ex) {
                Log.Error($"Unable to spawn creature with template \"{templateName}\". Reason: {ex}");
                return null;
            }
        }

        public virtual Point3? GetRandomChunkSpawnPoint(SpawnChunk chunk, SpawnLocationType spawnLocationType) {
            long originX = (long)chunk.Point.X * TerrainColumn.Size;
            long originZ = (long)chunk.Point.Y * TerrainColumn.Size;
            for (int i = 0; i < 5; i++) {
                long x = originX + m_random.Int(0, TerrainColumn.SizeMinusOne);
                int y = m_random.Int(10, 246);
                long z = originZ + m_random.Int(0, TerrainColumn.SizeMinusOne);
                if (TryCreateSpawnPoint(x, y, z, out Point3 spawnPoint)
                    && ProcessSpawnPoint(spawnPoint, spawnLocationType) is Point3 result) {
                    return result;
                }
            }
            return null;
        }

        public virtual Point3? GetRandomSpawnPoint(Camera camera, SpawnLocationType spawnLocationType) =>
            GetRandomSpawnPoint(camera.ViewPosition, spawnLocationType);

        Point3? GetRandomSpawnPoint(Vector3 position, SpawnLocationType spawnLocationType) {
            double originX = Math.Floor(position.X);
            double originZ = Math.Floor(position.Z);
            if (!(originX is >= int.MinValue and <= int.MaxValue)
                || !(originZ is >= int.MinValue and <= int.MaxValue)
                || !float.IsFinite(position.Y)) {
                return null;
            }
            int originY = Terrain.ToCell(position.Y);
            for (int i = 0; i < 10; i++) {
                long x = (long)originX + m_random.Sign() * m_random.Int(24, 48);
                long y = Math.Clamp((long)originY + m_random.Int(-30, 30), 2, TerrainColumn.Height - 2);
                long z = (long)originZ + m_random.Sign() * m_random.Int(24, 48);
                if (TryCreateSpawnPoint(x, y, z, out Point3 spawnPoint)
                    && ProcessSpawnPoint(spawnPoint, spawnLocationType) is Point3 result) {
                    return result;
                }
            }
            return null;
        }

        static bool TryCreateSpawnPoint(long x, long y, long z, out Point3 point) {
            if (x is < int.MinValue or > int.MaxValue || z is < int.MinValue or > int.MaxValue) {
                point = default;
                return false;
            }
            point = new Point3((int)x, (int)Math.Clamp(y, int.MinValue, int.MaxValue), (int)z);
            return true;
        }

        public virtual Point3? ProcessSpawnPoint(Point3 spawnPoint, SpawnLocationType spawnLocationType) {
            TerrainColumn column = m_subsystemTerrain.Terrain.GetColumnAtCell(spawnPoint.X, spawnPoint.Z);
            if (column == null || column.State <= TerrainColumnState.InvalidPropagatedLight) {
                return null;
            }
            int centerY = Math.Clamp(spawnPoint.Y, 1, TerrainColumn.Height - 2);
            Point3 candidate = new(spawnPoint.X, centerY, spawnPoint.Z);
            if (TestSpawnPoint(column, candidate, spawnLocationType)) {
                return candidate;
            }
            for (int offset = 1; offset <= SpawnSearchRadius; offset++) {
                candidate.Y = centerY + offset;
                if (TestSpawnPoint(column, candidate, spawnLocationType)) {
                    return candidate;
                }
                candidate.Y = centerY - offset;
                if (TestSpawnPoint(column, candidate, spawnLocationType)) {
                    return candidate;
                }
            }
            return null;
        }

        public virtual bool TestSpawnPoint(Point3 spawnPoint, SpawnLocationType spawnLocationType) {
            if (spawnPoint.Y is <= 3 or >= TerrainColumn.Height - 3) {
                return false;
            }
            TerrainColumn column = m_subsystemTerrain.Terrain.GetColumnAtCell(spawnPoint.X, spawnPoint.Z);
            return TestSpawnPoint(column, spawnPoint, spawnLocationType);
        }

        bool TestSpawnPoint(TerrainColumn column, Point3 spawnPoint, SpawnLocationType location) {
            if (column == null || spawnPoint.Y is <= 3 or >= TerrainColumn.Height - 3) {
                return false;
            }
            int firstY = location == SpawnLocationType.Water ? spawnPoint.Y : spawnPoint.Y - 1;
            long foundation;
            long body;
            long head;
            lock (column.SectionMutationLock) {
                if (column.Shafts == null || column.State <= TerrainColumnState.InvalidPropagatedLight) {
                    return false;
                }
                // 三个格子最多跨两个分段。驻留检查与读取使用同一次列锁。
                uint requiredSections = (1u << (firstY >> TerrainColumn.SizeBits)) | (1u << ((firstY + 2) >> TerrainColumn.SizeBits));
                uint residentSections = NetworkManager.IsClientRunning
                    ? column.NetworkSectionMask
                    : column.UsesLocalSectionStreaming ? column.ResidentSectionMask : (1u << TerrainColumn.SlicesCount) - 1;
                if ((residentSections & requiredSections) != requiredSections) {
                    return false;
                }
                int index = TerrainColumn.CalculateCellIndex(spawnPoint.X & TerrainColumn.SizeMinusOne, firstY,
                    spawnPoint.Z & TerrainColumn.SizeMinusOne);
                foundation = column.GetCellValueFast(index);
                body = column.GetCellValueFast(index + 1);
                head = column.GetCellValueFast(index + 2);
            }
            return IsSpawnPointSuitable(spawnPoint, location, foundation, body, head);
        }

        protected virtual bool IsSpawnPointSuitable(Point3 spawnPoint, SpawnLocationType location, long foundation, long body, long head) {
            var blocks = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks;
            if (location == SpawnLocationType.Water) {
                return blocks[Terrain.ExtractContents(foundation)] is WaterBlock
                    && !blocks[Terrain.ExtractContents(body)].IsCollidable_(body)
                    && !blocks[Terrain.ExtractContents(head)].IsCollidable_(head);
            }

            int lightDifference = m_subsystemSky.SkyLightValue - Terrain.ExtractLight(body);
            bool suitableLight = location switch {
                SpawnLocationType.Surface => lightDifference <= 3,
                SpawnLocationType.Cave => lightDifference >= 5,
                _ => throw new InvalidOperationException("Unknown spawn location type.")
            };
            if (!suitableLight) {
                return false;
            }
            Block foundationBlock = blocks[Terrain.ExtractContents(foundation)];
            Block bodyBlock = blocks[Terrain.ExtractContents(body)];
            Block headBlock = blocks[Terrain.ExtractContents(head)];
            return (foundationBlock.IsCollidable_(foundation) || foundationBlock is WaterBlock)
                && !bodyBlock.IsCollidable_(body) && bodyBlock is not WaterBlock
                && !headBlock.IsCollidable_(head) && headBlock is not WaterBlock;
        }

        public virtual float CalculateSpawnSuitability(CreatureType creatureType, Point3 spawnPoint) {
            float num = creatureType.SpawnSuitabilityFunction(creatureType, spawnPoint);
            if (CountCreatures(creatureType) > 8) {
                num *= 0.25f;
            }
            return num;
        }

        public virtual int CountCreatures(CreatureType creatureType) {
            int num = 0;
            foreach (ComponentBody body in m_subsystemBodies.Bodies) {
                if (body.Entity.ValuesDictionary.DatabaseObject.Name == creatureType.Name) {
                    num++;
                }
            }
            return num;
        }

        public virtual int CountCreatures(bool constantSpawn) {
            int num = 0;
            foreach (ComponentBody body in m_subsystemBodies.Bodies) {
                ComponentCreature componentCreature = body.Entity.FindComponent<ComponentCreature>();
                if (componentCreature != null
                    && componentCreature.ConstantSpawn == constantSpawn) {
                    num++;
                }
            }
            return num;
        }

        public virtual int CountCreaturesInArea(Vector2 c1, Vector2 c2, bool constantSpawn) {
            int num = 0;
            m_componentBodies.Clear();
            m_subsystemBodies.FindBodiesInArea(c1, c2, m_componentBodies);
            for (int i = 0; i < m_componentBodies.Count; i++) {
                ComponentBody componentBody = m_componentBodies.Array[i];
                ComponentCreature componentCreature = componentBody.Entity.FindComponent<ComponentCreature>();
                if (componentCreature != null && componentCreature.ConstantSpawn == constantSpawn
                    && IsPositionInArea(componentBody.Position, c1, c2)) {
                    num++;
                }
            }
            Point2 point = Terrain.ToChunk(c1);
            Point2 point2 = Terrain.ToChunk(c2);
            for (int j = point.X; j <= point2.X; j++) {
                for (int k = point.Y; k <= point2.Y; k++) {
                    SpawnChunk spawnChunk = m_subsystemSpawn.GetSpawnChunk(new Point2(j, k));
                    if (spawnChunk != null) {
                        foreach (SpawnEntityData data in spawnChunk.SpawnsData) {
                            if (data.ConstantSpawn == constantSpawn && IsPositionInArea(data.Position, c1, c2)
                                && !HasLiveCreatureInArea(data.EntityId, c1, c2, constantSpawn)) {
                                num++;
                            }
                        }
                    }
                }
            }
            return num;
        }

        bool HasLiveCreatureInArea(int entityId, Vector2 c1, Vector2 c2, bool constantSpawn) {
            // 退场动画期间，只有当前也计入此区域的活体能抵消同 ID 的休眠记录。
            if (entityId <= 0 || Project.FindEntity(entityId) is not Entity entity
                || entity.FindComponent<ComponentCreature>() is not ComponentCreature creature
                || creature.ConstantSpawn != constantSpawn) {
                return false;
            }
            foreach (ComponentBody body in entity.FindComponents<ComponentBody>()) {
                if (IsPositionInArea(body.Position, c1, c2) && m_subsystemBodies.Bodies.Contains(body)) {
                    return true;
                }
            }
            return false;
        }

        static bool IsPositionInArea(Vector3 position, Vector2 c1, Vector2 c2) =>
            position.X >= c1.X && position.X <= c2.X && position.Z >= c1.Y && position.Z <= c2.Y;

        public virtual int GetRandomWeightedItem(IEnumerable<float> items) {
            IEnumerable<float> enumerable = items as float[] ?? items.ToArray();
            float max = MathUtils.Max(enumerable.Sum(), 1f);
            float num = m_random.Float(0f, max);
            int num2 = 0;
            foreach (float item in enumerable) {
                if (num < item) {
                    return num2;
                }
                num -= item;
                num2++;
            }
            return -1;
        }

        public virtual SpawnLocationType GetRandomSpawnLocationType() {
            float num = m_random.Float();
            if (num <= 0.3f) {
                return SpawnLocationType.Surface;
            }
            if (num <= 0.6f) {
                return SpawnLocationType.Cave;
            }
            return SpawnLocationType.Water;
        }
    }
}
