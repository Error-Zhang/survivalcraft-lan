using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("CreatureSpawn")]
    public class SubsystemCreatureSpawn : Subsystem, IUpdateable {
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
        public List<CreatureType> m_creatureTypes = [];
        public Dictionary<ComponentCreature, bool> m_creatures = [];
        public DynamicArray<ComponentBody> m_componentBodies = [];
        public List<SpawnChunk> m_newSpawnChunks = [];
        public List<SpawnChunk> m_spawnChunks = [];

        public static SpawnLocationType[] m_spawnLocations = EnumUtils.GetEnumValues<SpawnLocationType>().Cast<SpawnLocationType>().ToArray();
        public static int m_totalLimit = 26;
        public static int m_areaLimit = 3;
        public static int m_areaRadius = 16;
        public static int m_totalLimitConstant = 6;
        public static int m_totalLimitConstantChallenging = 12;
        public static int m_areaLimitConstant = 4;
        public static int m_areaRadiusConstant = 42;
        public const float m_populationReductionConstant = 0.25f;

        public static Dictionary<string, Type> m_creatureSpawnRules = [];

        public Dictionary<ComponentCreature, bool>.KeyCollection Creatures => m_creatures.Keys;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public virtual void Update(float dt) {
            if (NetworkManager.IsClientRunning) {
                return;
            }

            if (m_subsystemGameInfo.WorldSettings.EnvironmentBehaviorMode == EnvironmentBehaviorMode.Living) {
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
                m_spawnChunks.Add(chunk);
                if (!chunk.IsSpawned) {
                    m_newSpawnChunks.Add(chunk);
                }
            };
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentCreature item in entity.FindComponents<ComponentCreature>()) {
                m_creatures.Add(item, true);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentCreature item in entity.FindComponents<ComponentCreature>()) {
                m_creatures.Remove(item);
            }
        }

        public virtual void InitializeCreatureTypes() {
            m_creatureTypes.AddRange(YamlCreatureSpawnRules.Load(this));
            ModsManager.HookAction(
                "InitializeCreatureTypes",
                modLoader => {
                    modLoader.InitializeCreatureTypes(this, m_creatureTypes);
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
                    if (m_creatureSpawnRules.TryGetValue(ruleTypeName, out Type ruleType)) {
                        try {
                            CreatureType rule = ResourceBindings.CreatureRuleFactories.TryGetValue(ruleType, out var factory)
                                ? factory(this, valuesDictionary1)
                                : (CreatureType)Activator.CreateInstance(ruleType, this, valuesDictionary1);
                            m_creatureTypes.Add(rule);
                        }
                        catch (Exception e) {
                            Log.Error($"An error occurred while initializing creature types from database. Reason: {e.Message}");
                        }
                    }
                }
            }
        }

        public virtual void SpawnRandomCreature() {
            if (CountCreatures(false) < m_totalLimit) {
                foreach (GameWidget gameWidget in m_subsystemViews.GameWidgets) {
                    Vector2 v = new(gameWidget.ActiveCamera.ViewPosition.X, gameWidget.ActiveCamera.ViewPosition.Z);
                    if (CountCreaturesInArea(v - new Vector2(68f), v + new Vector2(68f), false) >= 52) {
                        break;
                    }
                    SpawnLocationType spawnLocationType = GetRandomSpawnLocationType();
                    Point3? spawnPoint = GetRandomSpawnPoint(gameWidget.ActiveCamera, spawnLocationType);
                    if (spawnPoint.HasValue) {
                        Vector2 c2 = new Vector2(spawnPoint.Value.X, spawnPoint.Value.Z) - new Vector2(16f);
                        Vector2 c3 = new Vector2(spawnPoint.Value.X, spawnPoint.Value.Z) + new Vector2(16f);
                        if (CountCreaturesInArea(c2, c3, false) >= 3) {
                            break;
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
                }
            }
        }

        public virtual void SpawnChunkCreatures(SpawnChunk chunk, int maxAttempts, bool constantSpawn) {
            int num = constantSpawn
                ? m_subsystemGameInfo.WorldSettings.GameMode >= GameMode.Challenging ? m_totalLimitConstantChallenging : m_totalLimitConstant
                : m_totalLimit;
            int num2 = constantSpawn ? m_areaLimitConstant : m_areaLimit;
            float v = constantSpawn ? m_areaRadiusConstant : m_areaRadius;
            int num3 = CountCreatures(constantSpawn);
            Vector2 c2 = new Vector2(chunk.Point.X * 16, chunk.Point.Y * 16) - new Vector2(v);
            Vector2 c3 = new Vector2((chunk.Point.X + 1) * 16, (chunk.Point.Y + 1) * 16) + new Vector2(v);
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
                    spawnPoint.X += m_random.Int(-8, 8);
                    spawnPoint.Y += m_random.Int(-4, 8);
                    spawnPoint.Z += m_random.Int(-8, 8);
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
            for (int i = 0; i < 5; i++) {
                int x = 16 * chunk.Point.X + m_random.Int(0, 15);
                int y = m_random.Int(10, 246);
                int z = 16 * chunk.Point.Y + m_random.Int(0, 15);
                Point3? result = ProcessSpawnPoint(new Point3(x, y, z), spawnLocationType);
                if (result.HasValue) {
                    return result;
                }
            }
            return null;
        }

        public virtual Point3? GetRandomSpawnPoint(Camera camera, SpawnLocationType spawnLocationType) {
            for (int i = 0; i < 10; i++) {
                int x = Terrain.ToCell(camera.ViewPosition.X) + m_random.Sign() * m_random.Int(24, 48);
                int y = Math.Clamp(Terrain.ToCell(camera.ViewPosition.Y) + m_random.Int(-30, 30), 2, 254);
                int z = Terrain.ToCell(camera.ViewPosition.Z) + m_random.Sign() * m_random.Int(24, 48);
                Point3? result = ProcessSpawnPoint(new Point3(x, y, z), spawnLocationType);
                if (result.HasValue) {
                    return result;
                }
            }
            return null;
        }

        public virtual Point3? ProcessSpawnPoint(Point3 spawnPoint, SpawnLocationType spawnLocationType) {
            int x = spawnPoint.X;
            int num = Math.Clamp(spawnPoint.Y, 1, 254);
            int z = spawnPoint.Z;
            TerrainChunk chunkAtCell = m_subsystemTerrain.Terrain.GetChunkAtCell(x, z);
            if (chunkAtCell != null
                && chunkAtCell.State > TerrainChunkState.InvalidPropagatedLight) {
                for (int i = 0; i < 30; i++) {
                    Point3 point = new(x, num + i, z);
                    if (TestSpawnPoint(point, spawnLocationType)) {
                        return point;
                    }
                    Point3 point2 = new(x, num - i, z);
                    if (TestSpawnPoint(point2, spawnLocationType)) {
                        return point2;
                    }
                }
            }
            return null;
        }

        public virtual bool TestSpawnPoint(Point3 spawnPoint, SpawnLocationType spawnLocationType) {
            int x = spawnPoint.X;
            int y = spawnPoint.Y;
            int z = spawnPoint.Z;
            if (y <= 3
                || y >= TerrainChunk.Height - 3) {
                return false;
            }
            var blocks = m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks;
            switch (spawnLocationType) {
                case SpawnLocationType.Surface: {
                        int cellLightFast2 = m_subsystemTerrain.Terrain.GetCellLightFast(x, y, z);
                        if (m_subsystemSky.SkyLightValue - cellLightFast2 > 3) {
                            return false;
                        }
                        int cellValueFast7 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y - 1, z);
                        int cellValueFast8 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y, z);
                        int cellValueFast9 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y + 1, z);
                        Block block6 = blocks[Terrain.ExtractContents(cellValueFast7)];
                        Block block7 = blocks[Terrain.ExtractContents(cellValueFast8)];
                        Block block8 = blocks[Terrain.ExtractContents(cellValueFast9)];
                        if ((block6.IsCollidable_(cellValueFast7) || block6 is WaterBlock)
                            && !block7.IsCollidable_(cellValueFast8)
                            && !(block7 is WaterBlock)
                            && !block8.IsCollidable_(cellValueFast9)) {
                            return !(block8 is WaterBlock);
                        }
                        return false;
                    }
                case SpawnLocationType.Cave: {
                        int cellLightFast = m_subsystemTerrain.Terrain.GetCellLightFast(x, y, z);
                        if (m_subsystemSky.SkyLightValue - cellLightFast < 5) {
                            return false;
                        }
                        int cellValueFast4 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y - 1, z);
                        int cellValueFast5 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y, z);
                        int cellValueFast6 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y + 1, z);
                        Block block3 = blocks[Terrain.ExtractContents(cellValueFast4)];
                        Block block4 = blocks[Terrain.ExtractContents(cellValueFast5)];
                        Block block5 = blocks[Terrain.ExtractContents(cellValueFast6)];
                        if ((block3.IsCollidable_(cellValueFast4) || block3 is WaterBlock)
                            && !block4.IsCollidable_(cellValueFast5)
                            && !(block4 is WaterBlock)
                            && !block5.IsCollidable_(cellValueFast6)) {
                            return !(block5 is WaterBlock);
                        }
                        return false;
                    }
                case SpawnLocationType.Water: {
                        int cellContentsFast = m_subsystemTerrain.Terrain.GetCellContentsFast(x, y, z);
                        int cellValueFast2 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y + 1, z);
                        int cellValueFast3 = m_subsystemTerrain.Terrain.GetCellValueFast(x, y + 2, z);
                        Block obj = blocks[cellContentsFast];
                        Block block = blocks[Terrain.ExtractContents(cellValueFast2)];
                        Block block2 = blocks[Terrain.ExtractContents(cellValueFast3)];
                        if (obj is WaterBlock
                            && !block.IsCollidable_(cellValueFast2)) {
                            return !block2.IsCollidable_(cellValueFast3);
                        }
                        return false;
                    }
                default: throw new InvalidOperationException("Unknown spawn location type.");
            }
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
                if (componentCreature != null
                    && componentCreature.ConstantSpawn == constantSpawn) {
                    Vector3 position = componentBody.Position;
                    if (position.X >= c1.X
                        && position.X <= c2.X
                        && position.Z >= c1.Y
                        && position.Z <= c2.Y) {
                        num++;
                    }
                }
            }
            Point2 point = Terrain.ToChunk(c1);
            Point2 point2 = Terrain.ToChunk(c2);
            for (int j = point.X; j <= point2.X; j++) {
                for (int k = point.Y; k <= point2.Y; k++) {
                    SpawnChunk spawnChunk = m_subsystemSpawn.GetSpawnChunk(new Point2(j, k));
                    if (spawnChunk != null) {
                        foreach (SpawnEntityData spawnsDatum in spawnChunk.SpawnsData) {
                            if (spawnsDatum.ConstantSpawn == constantSpawn) {
                                Vector3 position2 = spawnsDatum.Position;
                                if (position2.X >= c1.X
                                    && position2.X <= c2.X
                                    && position2.Z >= c1.Y
                                    && position2.Z <= c2.Y) {
                                    num++;
                                }
                            }
                        }
                    }
                }
            }
            return num;
        }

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
