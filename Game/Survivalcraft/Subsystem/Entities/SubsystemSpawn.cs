using System.Globalization;
using System.Text;
using Engine;
using Engine.Serialization;
using Engine.Voxels;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Spawn")]
    public class SubsystemSpawn : Subsystem, IUpdateable {
        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemPlayers m_subsystemPlayers;

        public SubsystemGameWidgets m_subsystemViews;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemTime m_subsystemTime;

        public Random m_random = new();

        public double m_nextDiscardOldChunksTime = 1.0;

        public double m_nextVisitedTime = 1.0;

        public double m_nextChunkSpawnTime = 1.0;

        public double m_nextDespawnTime = 1.0;

        public Dictionary<Point2, SpawnChunk> m_chunks = [];

        public Dictionary<ComponentSpawn, bool> m_spawns = [];

        readonly HashSet<Point2> m_spawnedColumns = [];
        bool m_spawnPassActive;

        public float MaxChunkAge = 76800f;

        public float VisitedRadius = 8f;

        public float SpawnRadius = 48f;

        public float DespawnRadius = 60f;

        public Dictionary<ComponentSpawn, bool>.KeyCollection Spawns => m_spawns.Keys;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public virtual Action<SpawnChunk> SpawningChunk { get; set; }

        public virtual SpawnChunk GetSpawnChunk(Point2 point) {
            m_chunks.TryGetValue(point, out SpawnChunk value);
            return value;
        }

        public virtual void Update(float dt) {
            if (NetworkManager.IsClientRunning) {
                return;
            }

            if (m_subsystemTime.GameTime >= m_nextDiscardOldChunksTime) {
                m_nextDiscardOldChunksTime = m_subsystemTime.GameTime + 60.0;
                DiscardOldChunks();
            }
            if (m_subsystemTime.GameTime >= m_nextVisitedTime) {
                m_nextVisitedTime = m_subsystemTime.GameTime + 5.0;
                UpdateLastVisitedTime();
            }
            if (m_subsystemTime.GameTime >= m_nextChunkSpawnTime) {
                m_nextChunkSpawnTime = m_subsystemTime.GameTime + 4.0;
                SpawnChunks();
            }
            if (m_subsystemTime.GameTime >= m_nextDespawnTime) {
                m_nextDespawnTime = m_subsystemTime.GameTime + 2.0;
                DespawnChunks();
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemViews = Project.FindSubsystem<SubsystemGameWidgets>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            foreach (KeyValuePair<string, object> item in valuesDictionary.GetValue<ValuesDictionary>("Chunks")) {
                ValuesDictionary valuesDictionary2 = (ValuesDictionary)item.Value;
                SpawnChunk spawnChunk = new() {
                    Point = HumanReadableConverter.ConvertFromString<Point2>(item.Key),
                    IsSpawned = valuesDictionary2.GetValue<bool>("IsSpawned"),
                    LastVisitedTime = valuesDictionary2.GetValue<double>("LastVisitedTime")
                };
                object obj = valuesDictionary2.GetValue("SpawnsData", new object());
                if (obj is string str) {
                    LoadSpawnsData(str, spawnChunk.SpawnsData);
                }
                else if (obj is ValuesDictionary data) {
#pragma warning disable CS0612 // 类型或成员已过时
                    LoadSpawnsData(data, spawnChunk.SpawnsData);
#pragma warning restore CS0612 // 类型或成员已过时
                }
                m_chunks[spawnChunk.Point] = spawnChunk;
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ValuesDictionary valuesDictionary2 = new();
            valuesDictionary.SetValue("Chunks", valuesDictionary2);
            foreach (SpawnChunk value2 in m_chunks.Values) {
                if (value2.LastVisitedTime.HasValue) {
                    ValuesDictionary valuesDictionary3 = new();
                    valuesDictionary2.SetValue(HumanReadableConverter.ConvertToString(value2.Point), valuesDictionary3);
                    valuesDictionary3.SetValue("IsSpawned", value2.IsSpawned);
                    valuesDictionary3.SetValue("LastVisitedTime", value2.LastVisitedTime.Value);
                    /*ValuesDictionary v = [];
                    SaveSpawnsData(v, value2.SpawnsData);
                    valuesDictionary3.SetValue("SpawnsData", v);*/
                    string text = SaveSpawnsData(value2.SpawnsData);
                    if (!string.IsNullOrEmpty(text)) {
                        valuesDictionary3.SetValue("SpawnsData", text);
                    }
                }
            }
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentSpawn item in entity.FindComponents<ComponentSpawn>()) {
                m_spawns.Add(item, true);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentSpawn item in entity.FindComponents<ComponentSpawn>()) {
                m_spawns.Remove(item);
            }
        }

        public virtual SpawnChunk GetOrCreateSpawnChunk(Point2 point) {
            SpawnChunk spawnChunk = GetSpawnChunk(point);
            if (spawnChunk == null) {
                spawnChunk = new SpawnChunk { Point = point };
                m_chunks.Add(point, spawnChunk);
            }
            return spawnChunk;
        }

        public virtual void DiscardOldChunks() {
            List<Point2> list = new();
            foreach (SpawnChunk value in m_chunks.Values) {
                if (!value.LastVisitedTime.HasValue
                    || m_subsystemGameInfo.TotalElapsedGameTime - value.LastVisitedTime.Value > MaxChunkAge) {
                    list.Add(value.Point);
                }
            }
            foreach (Point2 item in list) {
                m_chunks.Remove(item);
            }
        }

        public virtual void UpdateLastVisitedTime() {
            foreach (ComponentPlayer componentPlayer in m_subsystemPlayers.ComponentPlayers) {
                Vector2 v = new(componentPlayer.ComponentBody.Position.X, componentPlayer.ComponentBody.Position.Z);
                Vector2 p = v - new Vector2(VisitedRadius);
                Vector2 p2 = v + new Vector2(VisitedRadius);
                Point2 point = Terrain.ToChunk(p);
                Point2 point2 = Terrain.ToChunk(p2);
                for (int i = point.X; i <= point2.X; i++) {
                    for (int j = point.Y; j <= point2.Y; j++) {
                        SpawnChunk spawnChunk = GetSpawnChunk(new Point2(i, j));
                        if (spawnChunk != null) {
                            spawnChunk.LastVisitedTime = m_subsystemGameInfo.TotalElapsedGameTime;
                        }
                    }
                }
            }
        }

        public virtual void SpawnChunks() {
            float spawnRadius = SpawnRadius;
            if (m_spawnPassActive || !float.IsFinite(spawnRadius) || spawnRadius <= 0f) {
                return;
            }

            m_spawnPassActive = true;
            try {
                Terrain terrain = m_subsystemTerrain.Terrain;
                TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
                double radiusSquared = (double)spawnRadius * spawnRadius;
                foreach (GameWidget view in m_subsystemViews.GameWidgets) {
                    Vector2 center = view.ActiveCamera.ViewPosition.XZ;
                    if (!float.IsFinite(center.X) || !float.IsFinite(center.Y)) {
                        continue;
                    }
                    foreach (Point2 point in VoxelStreamingWindow.EnumerateColumns(center, spawnRadius)) {
                        // 同一列可能出现在多个分屏中。每轮只通知一次生成规则。
                        if (VoxelStreamingWindow.GetSquaredColumnDistance(center, point) >= radiusSquared
                            || !m_spawnedColumns.Add(point)
                            || terrain.GetColumnAtCoords(point) is not { State: >= TerrainColumnState.InvalidVertices1 }) {
                            continue;
                        }

                        SpawnChunk chunk = GetOrCreateSpawnChunk(point);
                        RestoreSpawnChunk(chunk, updater);
                        SpawningChunk?.Invoke(chunk);
                        chunk.IsSpawned = true;
                    }
                }
            }
            finally {
                m_spawnedColumns.Clear();
                m_spawnPassActive = false;
            }
        }

        internal void RestoreSpawnChunk(SpawnChunk chunk, TerrainUpdater updater) {
            List<SpawnEntityData> pending = chunk.SpawnsData;
            int count = pending.Count;
            int retained = 0;
            int next = 0;
            try {
                for (; next < count; next++) {
                    SpawnEntityData data = pending[next];
                    Point3 coordinates = VoxelChunk.GetChunkCoordinates(Terrain.ToCell(data.Position));
                    // 活体可能还在播放退场动画。缺少对应高度的地形时也保留休眠记录。
                    if (!updater.IsLocalSectionLoaded(coordinates)
                        || data.EntityId != 0 && Project.FindEntity(data.EntityId) != null
                        || SpawnEntity(data) == null) {
                        pending[retained++] = data;
                    }
                }
            }
            finally {
                // 已成功恢复的记录即使遇到后续失败也要移除，避免重试时再生成一次。
                pending.RemoveRange(retained, next - retained);
            }
        }

        public virtual void DespawnChunks() {
            List<ComponentSpawn> list = new(0);
            foreach (ComponentSpawn key in m_spawns.Keys) {
                if (!key.AutoDespawn || key.IsDespawning) {
                    continue;
                }

                Vector3 position = key.ComponentFrame.Position;
                bool keepActive = false;
                Point3 coordinates = VoxelChunk.GetChunkCoordinates(Terrain.ToCell(position));
                if (m_subsystemTerrain.TerrainUpdater.IsCollisionSectionLoaded(coordinates)) {
                    foreach (GameWidget view in m_subsystemViews.GameWidgets) {
                        if (Vector2.DistanceSquared(position.XZ, view.ActiveCamera.ViewPosition.XZ) <= DespawnRadius * DespawnRadius) {
                            keepActive = true;
                            break;
                        }
                    }
                }

                if (!keepActive) {
                    list.Add(key);
                }
            }
            foreach (ComponentSpawn item in list) {
                Point2 point = Terrain.ToChunk(item.ComponentFrame.Position.XZ);
                SpawnEntityData data = new() {
                    TemplateName = item.Entity.ValuesDictionary.DatabaseObject.Name,
                    Position = item.ComponentFrame.Position,
                    ConstantSpawn = item.ComponentCreature?.ConstantSpawn ?? false,
                    Data = string.Empty,
                    EntityId = item.Entity.Id
                };
                ModsManager.HookAction(
                    "OnSaveSpawnData",
                    loader => {
                        loader.OnSaveSpawnData(item, data);
                        return false;
                    }
                );
                item.Despawn();
                SpawnChunk chunk = GetOrCreateSpawnChunk(point);
                chunk.LastVisitedTime = m_subsystemGameInfo.TotalElapsedGameTime;
                chunk.SpawnsData.Add(data);
            }
        }

        public virtual Entity SpawnEntity(SpawnEntityData data) {
            if (NetworkManager.IsClientRunning) {
                return null;
            }

            try {
                GameDatabase database = Project.GameDatabase;
                DatabaseObject template = database.Database.FindDatabaseObject(data.TemplateName, database.EntityTemplateType, true);
                ValuesDictionary valuesDictionary = database.CreateEntityTemplateValues(template);
                Entity entity = Project.CreateEntity(valuesDictionary, data.EntityId);
                ModsManager.HookAction(
                    "OnReadSpawnData",
                    loader => {
                        loader.OnReadSpawnData(entity, data);
                        return false;
                    }
                );
                entity.FindComponent<ComponentBody>(true).Position = data.Position;
                entity.FindComponent<ComponentBody>(true).Rotation = Quaternion.CreateFromAxisAngle(
                    Vector3.UnitY,
                    m_random.Float(0f, (float)Math.PI * 2f)
                );
                ComponentCreature componentCreature = entity.FindComponent<ComponentCreature>();
                if (componentCreature != null) {
                    componentCreature.ConstantSpawn = data.ConstantSpawn;
                }
                Project.AddEntity(entity);
                return entity;
            }
            catch (Exception ex) {
                Log.Error($"Unable to spawn entity with template \"{data.TemplateName}\". Reason: {ex}");
                return null;
            }
        }

        [Obsolete]
        public virtual void LoadSpawnsData(ValuesDictionary loadData, List<SpawnEntityData> creaturesData) {
            foreach ((ValuesDictionary item, SpawnEntityData data) in from ValuesDictionary item in loadData.Values
                                                                      let data = new SpawnEntityData()
                                                                      select (item, data)) {
                data.ConstantSpawn = item.GetValue<bool>("c");
                data.Position = item.GetValue<Vector3>("p");
                data.TemplateName = item.GetValue<string>("n");
                object obj = item.GetValue("d", new object());
                data.Data = obj is string str ? str : string.Empty;
                creaturesData.Add(data);
            }
        }

        public virtual void LoadSpawnsData(string data, List<SpawnEntityData> creaturesData) {
            string[] array = data.Split([';'], StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < array.Length; i++) {
                string[] array2 = array[i].Split(new[] { ',' });
                if (array2.Length < 4) {
                    throw new InvalidOperationException("Invalid spawn data string.");
                }
                SpawnEntityData spawnEntityData = new() {
                    TemplateName = array2[0],
                    Position = new Vector3 {
                        X = float.Parse(array2[1], CultureInfo.InvariantCulture),
                        Y = float.Parse(array2[2], CultureInfo.InvariantCulture),
                        Z = float.Parse(array2[3], CultureInfo.InvariantCulture)
                    }
                };
                if (array2.Length >= 5) {
                    spawnEntityData.ConstantSpawn = bool.Parse(array2[4]);
                }
                spawnEntityData.Data = array2.Length >= 6 ? array2[5] : string.Empty;
                if (array2.Length >= 7) {
                    spawnEntityData.EntityId = int.Parse(array2[6]);
                }
                creaturesData.Add(spawnEntityData);
            }
        }

        [Obsolete]
        public virtual void SaveSpawnsData(ValuesDictionary saveData, List<SpawnEntityData> spawnsData) {
            int i = 0;
            foreach (SpawnEntityData d in spawnsData) {
                ValuesDictionary v2 = [];
                v2.SetValue("c", d.ConstantSpawn);
                v2.SetValue("p", d.Position);
                v2.SetValue("n", d.TemplateName);
                v2.SetValue("d", d.Data);
                saveData.SetValue($"{i++}", v2);
            }
        }

        public virtual string SaveSpawnsData(List<SpawnEntityData> spawnsData) {
            StringBuilder stringBuilder = new();
            foreach (SpawnEntityData spawnEntityData in spawnsData) {
                stringBuilder.Append(spawnEntityData.TemplateName);
                stringBuilder.Append(',');
                stringBuilder.Append((MathF.Round(spawnEntityData.Position.X * 10f) / 10f).ToString(CultureInfo.InvariantCulture));
                stringBuilder.Append(',');
                stringBuilder.Append((MathF.Round(spawnEntityData.Position.Y * 10f) / 10f).ToString(CultureInfo.InvariantCulture));
                stringBuilder.Append(',');
                stringBuilder.Append((MathF.Round(spawnEntityData.Position.Z * 10f) / 10f).ToString(CultureInfo.InvariantCulture));
                stringBuilder.Append(',');
                stringBuilder.Append(spawnEntityData.ConstantSpawn.ToString());
                stringBuilder.Append(',');
                if (spawnEntityData.Data?.Length > 0) {
                    stringBuilder.Append(spawnEntityData.Data);
                }
                stringBuilder.Append(',');
                stringBuilder.Append(spawnEntityData.EntityId.ToString());
                stringBuilder.Append(';');
            }
            return stringBuilder.ToString();
        }
    }
}
