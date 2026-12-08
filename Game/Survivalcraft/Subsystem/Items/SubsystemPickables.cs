using Engine;
using Engine.Graphics;
using Engine.Serialization;

using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Pickables")]
    public class SubsystemPickables : Subsystem, IDrawable, IUpdateable {

        public SubsystemAudio m_subsystemAudio;

        public SubsystemPlayers m_subsystemPlayers;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemSky m_subsystemSky;

        public SubsystemTime m_subsystemTime;

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemParticles m_subsystemParticles;

        public SubsystemExplosions m_subsystemExplosions;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

        public SubsystemFireBlockBehavior m_subsystemFireBlockBehavior;

        public SubsystemFluidBlockBehavior m_subsystemFluidBlockBehavior;

        [Obsolete("该字段已弃用，掉落物被玩家的拾取逻辑被转移到ComponentPickableGathererPlayer中")]
        public List<ComponentPlayer> m_tmpPlayers = [];

        public List<Pickable> m_pickables = [];

        public List<Pickable> m_pickablesToRemove = [];

        /// <summary>掉落物方块绘制容量需求账本（增删自报，绘制前据此预扩容共享批次）。</summary>
        readonly BlockDrawDemandLedger m_blockDemandLedger = new();

        public PrimitivesRenderer3D m_primitivesRenderer = new();

        public Random m_random = new();

        public DrawBlockEnvironmentData m_drawBlockEnvironmentData = new();

        public static int[] m_drawOrders = [10];

        /// <summary>
        /// 单帧允许掉落物播放音效的最大次数（水花/燃烧等同质音效风暴限流）。
        /// </summary>
        public static int MaxSoundPlayInOneFrame = 10;

        int m_soundPlaysInFrame;

        /// <summary>
        /// 带每帧次数上限的音效播放；超限直接丢弃，防止大量掉落物同步入水时音效风暴拖垮 Update。
        /// </summary>
        public void PlayRandomSound(string directory, float volume, float pitch, Vector3 position, float minDistance, bool autoDelay) {
            if (m_soundPlaysInFrame >= MaxSoundPlayInOneFrame) {
                return;
            }
            m_soundPlaysInFrame++;
            m_subsystemAudio.PlayRandomSound(directory, volume, pitch, position, minDistance, autoDelay);
        }

        readonly Dictionary<int, Pickable> m_pickablesById = [];

        public bool PickableAction(int id, Action<Pickable> action, bool requestSync = true) {
            lock (m_lock) {
                if (m_pickablesById.TryGetValue(id, out Pickable pickable) && pickable != null) {
                    action?.Invoke(pickable);
                    return true;
                }
            }
            if (requestSync
                && NetworkManager.IsClientRunning) {
                ModsManager.HookAction("OnNetworkPickableRequestSync", loader => loader.OnNetworkPickableRequestSync(id));
            }
            return false;
        }

        public ReadOnlyList<Pickable> Pickables {
            get {
                lock (m_lock) {
                    return new ReadOnlyList<Pickable>(m_pickables);
                }
            }
        }

        public int[] DrawOrders => m_drawOrders;

        public virtual Action<Pickable> PickableAdded { get; set; }
        public virtual Action<Pickable> PickableRemoved { get; set; }
        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        readonly Lock m_lock = new();

        public virtual Pickable AddPickable(Pickable pickable) {
            pickable = RegisterPickable(pickable, null, out bool added);
            if (added) {
                PickableAdded?.Invoke(pickable);
                if (!NetworkManager.IsClientRunning) {
                    ModsManager.HookAction("OnNetworkPickableCreated", loader => loader.OnNetworkPickableCreated(pickable));
                }
            }
            return pickable;
        }

        Pickable RegisterPickable(Pickable pickable, ValuesDictionary savedValues, out bool added) {
            added = false;
            if (pickable == null) {
                return null;
            }
            int requestedId = pickable.Id;
            lock (m_lock) {
                if (pickable.RegistrationOwner != null) {
                    return pickable.RegistrationOwner == this ? pickable : null;
                }
            }
            if (savedValues == null && pickable.CreationTime == 0) {
                pickable.CreationTime = m_subsystemGameInfo.TotalElapsedGameTime;
            }
            Pickable original = pickable;
            ModsManager.HookAction(
                "OnPickableAdded",
                loader => {
                    loader.OnPickableAdded(this, ref pickable, savedValues);
                    return pickable == null;
                }
            );
            if (pickable == null) {
                return null;
            }

            lock (m_lock) {
                if (pickable.RegistrationOwner != null) {
                    return ReferenceEquals(pickable, original) && pickable.RegistrationOwner == this ? pickable : null;
                }
                // 服务器同步和存档提供的编号属于这次登记，即使模组替换了掉落物。
                int id = requestedId != 0 ? requestedId : pickable.Id;
                if (id == 0 || (savedValues != null && m_pickablesById.ContainsKey(id))) {
                    id = FindAvailableId();
                }
                if (id == 0 || m_pickablesById.ContainsKey(id)) {
                    return null;
                }
                if (savedValues == null && pickable.CreationTime == 0) {
                    pickable.CreationTime = original.CreationTime;
                }
                BookDrawDemand(pickable);
                pickable.Id = id;
                pickable.RegistrationOwner = this;
                m_pickablesById.Add(id, pickable);
                m_pickables.Add(pickable);
                added = true;
                return pickable;
            }
        }

        public bool RemovePickable(Pickable pickable) => RemovePickable(pickable, publishRemoval: false);

        bool RemovePickable(Pickable pickable, bool publishRemoval) {
            int id;
            lock (m_lock) {
                if (pickable?.RegistrationOwner != this) {
                    return false;
                }
                int index = m_pickables.FindIndex(item => ReferenceEquals(item, pickable));
                if (index < 0) {
                    return false;
                }
                id = pickable.Id;
                m_pickables.RemoveAt(index);
                // 用入场时记录的需求冲销，物品值可能在腐烂或同步时变过。
                m_blockDemandLedger.Book(pickable.BookedDrawDemand, -1);
                pickable.BookedDrawDemand = null;
                // 发布删除期间保留编号，查询已不再返回这个掉落物。
                m_pickablesById[id] = null;
            }
            try {
                if (publishRemoval) {
                    ModsManager.HookAction("OnNetworkPickableDeleted", loader => loader.OnNetworkPickableDeleted(pickable));
                }
            }
            finally {
                lock (m_lock) {
                    m_pickablesById.Remove(id);
                    pickable.RegistrationOwner = null;
                }
            }
            PickableRemoved?.Invoke(pickable);
            return true;
        }

        void BookDrawDemand(Pickable pickable) {
            if (GameRuntimeServices.IsHeadless) {
                return;
            }
            pickable.BookedDrawDemand = BlockRenderer.GetBlockDrawDemand(pickable.Value, m_subsystemTerrain);
            m_blockDemandLedger.Book(pickable.BookedDrawDemand, 1);
        }

        public virtual Pickable AddPickable(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix) =>
            AddPickable(value, count, position, velocity, stuckMatrix, null);

        public virtual Pickable AddPickable(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner) {
            if (NetworkManager.IsClientRunning) {
                return null;
            }
            return AddPickable<Pickable>(value, count, position, velocity, stuckMatrix, owner);
        }

        public virtual Pickable CreatePickable(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner) =>
            CreatePickable<Pickable>(value, count, position, velocity, stuckMatrix, owner);

        public virtual Pickable CreatePickable(int? id, long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner) =>
            CreatePickable<Pickable>(id, value, count, position, velocity, stuckMatrix, owner);

        public virtual T CreatePickable<T>(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner)
            where T : Pickable, new() =>
            CreatePickable<T>(null, value, count, position, velocity, stuckMatrix, owner);

        public virtual T CreatePickable<T>(int? id, long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner)
            where T : Pickable, new() {
            try {
                T pickable = new();
                pickable.InitializeData(
                    () => m_subsystemTerrain.Terrain,
                    () => m_drawBlockEnvironmentData,
                    DefaultCalcVisibilityRange,
                    () => m_subsystemSky.CalculateFog,
                    () => m_primitivesRenderer
                );
                pickable.Initialize(value, count, position, velocity, stuckMatrix, owner);
                pickable.Id = id.GetValueOrDefault();
                pickable.CreationTime = m_subsystemGameInfo.TotalElapsedGameTime;
                return pickable;
            }
            catch (Exception e) {
                Log.Error($"Pickable create error: {e}");
                return null;
            }
        }

        public virtual T AddPickable<T>(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix, Entity owner)
            where T : Pickable, new() {
            try {
                T pickable = CreatePickable<T>(value, count, position, velocity, stuckMatrix, owner);
                Pickable pickable2 = AddPickable(pickable);
                return pickable2 as T;
            }
            catch (Exception e) {
                Log.Error($"Pickable add error: {e}");
                return null;
            }
        }

        public virtual void Draw(Camera camera, int drawOrder) {
            if (GameRuntimeServices.IsHeadless) {
                return;
            }
            double totalElapsedGameTime = m_subsystemGameInfo.TotalElapsedGameTime;
            m_drawBlockEnvironmentData.SubsystemTerrain = m_subsystemTerrain;
            Matrix matrix = Matrix.CreateRotationY((float)MathUtils.Remainder(totalElapsedGameTime, 6.2831854820251465));
            lock (m_lock) {
                // 按账本对方块批次一次性精确预扩容：消除逐块扩容爬坡（DynamicArray 精确扩容下大批量入队是 O(N²) 拷贝）；
                // 与记账同锁（lock 为模组多线程防御，原版无锁），避免读到记账中途的账本
                if (m_blockDemandLedger.Demand.Count > 0) {
                    Texture2D blocksTexture = m_subsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture;
                    foreach (KeyValuePair<TexturedBatchKey, (int Verts, int Idxs)> entry in m_blockDemandLedger.Demand) {
                        BlockRenderer.GetTexturedBatch(m_primitivesRenderer, blocksTexture, entry.Key)
                            .EnsureCapacity(entry.Value.Verts, entry.Value.Idxs);
                    }
                }
                foreach (Pickable pickable in m_pickables) {
                    try {
                        pickable.Project = Project;
                        pickable.Draw(camera, drawOrder, totalElapsedGameTime, matrix);
                    }
                    catch (Exception e) {
                        if (pickable.LogDrawError) {
                            Log.Error($"Pickable draw error: {e}");
                            pickable.LogDrawError = false;
                        }
                    }
                }
            }
            m_primitivesRenderer.Flush(camera.ViewProjectionMatrix);
        }

        public virtual void Update(float dt) {
            m_soundPlaysInFrame = 0;
            Pickable[] removals;
            lock (m_lock) {
                foreach (Pickable pickable in m_pickables) {
                    if (pickable.ToRemove) {
                        m_pickablesToRemove.Add(pickable);
                    }
                    else {
                        try {
                            pickable.Project = Project;
                            pickable.Update(dt);
                        }
                        catch (Exception e) {
                            Log.Error($"Pickable update error: {e}");
                            pickable.ToRemove = true;
                        }
                    }
                }
                removals = m_pickablesToRemove.ToArray();
                m_pickablesToRemove.Clear();
            }
            foreach (Pickable item in removals) {
                RemovePickable(item, publishRemoval: !NetworkManager.IsClientRunning);
            }
            lock (m_lock) {
                if (NetworkManager.IsServerRunning
                    && Time.PeriodicEvent(0.1, 0.0)
                    && m_pickables.Count > 0) {
                    List<Pickable> pickablesToUpdate = [];
                    foreach (Pickable pickable in m_pickables) {
                        if (!pickable.LastPosition.HasValue
                            || Vector3.DistanceSquared(pickable.LastPosition.Value, pickable.Position) > 0.0001f) {
                            pickablesToUpdate.Add(pickable);
                            pickable.LastPosition = pickable.Position;
                        }
                    }
                    if (pickablesToUpdate.Count > 0) {
                        NetworkManager.QueuePickableUpdate(pickablesToUpdate);
                    }
                }
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemExplosions = Project.FindSubsystem<SubsystemExplosions>(true);
            m_subsystemBlockBehaviors = Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            m_subsystemFireBlockBehavior = Project.FindSubsystem<SubsystemFireBlockBehavior>(true);
            m_subsystemFluidBlockBehavior = Project.FindSubsystem<SubsystemFluidBlockBehavior>(true);
            foreach (ValuesDictionary item in valuesDictionary.GetValue<ValuesDictionary>("Pickables").Values.Where(v => v is ValuesDictionary)) {
                try {
                    string className = item.GetValue("Class", typeof(Pickable).FullName);
                    Type type = TypeCache.FindType(className, false, true);
#pragma warning disable IL2072
                    if (Activator.CreateInstance(type) is Pickable pickable) {
#pragma warning restore IL2072
                        pickable.Project = Project;
                        pickable.InitializeData(
                            () => m_subsystemTerrain.Terrain,
                            () => m_drawBlockEnvironmentData,
                            DefaultCalcVisibilityRange,
                            () => m_subsystemSky.CalculateFog,
                            () => m_primitivesRenderer
                        );
                        pickable.Load(item);
                        RegisterPickable(pickable, item, out _);
                    }
                }
                catch (Exception ex) {
                    Log.Error("Pickable Loaded Error");
                    Log.Error(ex);
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            ValuesDictionary valuesDictionary2 = new();
            valuesDictionary.SetValue("Pickables", valuesDictionary2);
            int num = 0;
            lock (m_lock) {
                foreach (Pickable pickable in m_pickables) {
                    ValuesDictionary valuesDictionary3 = new();
                    pickable.Save(valuesDictionary3);
                    ModsManager.HookAction(
                        "SavePickable",
                        loader => {
                            loader.SavePickable(this, pickable, ref valuesDictionary3);
                            return false;
                        }
                    );
                    valuesDictionary2.SetValue(num.ToString(), valuesDictionary3);
                    num++;
                }
            }
        }

        public void PlayPickableCollectedSound(Pickable pickable) {
            m_subsystemAudio.PlaySound("Audio/PickableCollected", 0.7f, -0.4f, pickable.Position, 2f, false);
        }

        public float DefaultCalcVisibilityRange() => Math.Min(m_subsystemSky.VisibilityRange, 30);

        public virtual ushort FindAvailableId() {
            lock (m_lock) {
                for (ushort i = 1; i < ushort.MaxValue; i++) {
                    if (!m_pickablesById.ContainsKey(i)) {
                        return i;
                    }
                }
                return 0;
            }
        }
    }
}


