using System.Diagnostics;
using System.Text;
using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("Update")]
    public class SubsystemUpdate : Subsystem {
        public class UpdateableInfo {
            public float FloatUpdateOrder;

            public int Sequence;
        }

        public SubsystemTime m_subsystemTime;

        public float DefaultFixedTimeStep => m_subsystemTime.DefaultFixedTimeStep;
        public int DefaultFixedUpdateStep => m_subsystemTime.DefaultFixedUpdateStep;

        readonly Dictionary<IUpdateable, UpdateableInfo> m_updateables = [];

        readonly Dictionary<IUpdateable, bool> m_toAddOrRemove = [];

        readonly List<IUpdateable> m_sortedUpdateables = [];
        readonly Dictionary<Type, DebugInfo> m_debugInfos = [];
        readonly Stopwatch m_debugStopwatch = new();
        public bool UpdateTimeDebug = false;
        readonly List<KeyValuePair<IUpdateable, bool>> m_pendingUpdateableChanges = [];
        readonly FixedUpdateScheduler m_fixedUpdates;
        int m_nextUpdateableSequence;
        int m_fixedUpdatePhase;
        bool? m_useFixedBodyPhysics;

        public SubsystemUpdate() {
            m_fixedUpdates = new(UpdateFixedParticipant);
        }

        public int UpdateablesCount => m_updateables.Count;

        /// <summary>
        /// 查询更新对象是否已登记，供无窗口诊断和测试使用。
        /// </summary>
        public bool ContainsUpdateable(IUpdateable updateable) => m_updateables.ContainsKey(updateable);

        /// <summary>
        /// 查询更新对象是否已经进入当前排序列表，供无窗口诊断和测试使用。
        /// </summary>
        public bool IsSortedUpdateable(IUpdateable updateable) => m_sortedUpdateables.Contains(updateable);

        internal bool TryGetDebugInfoForTesting(Type type, out DebugInfo debugInfo) =>
            m_debugInfos.TryGetValue(type, out debugInfo);
        public int UpdatesPerFrame { get; set; }
        public long UpdateTick { get; private set; }
        public long FixedUpdateTick => m_fixedUpdates.Tick;
        public double FixedUpdateInterpolationAlpha => m_fixedUpdates.InterpolationAlpha;
        public TimeSpan DroppedFixedUpdateTime => m_fixedUpdates.DroppedTime;
        // 会话时间独立于暂停和睡眠加速，每个真实帧只累计一次。
        public double ElapsedUpdateTime { get; private set; }

        public virtual void Update() => Update(
            Time.FrameDuration,
            TimeSpan.FromSeconds(Time.FrameStartTime) - TimeSpan.FromSeconds(Time.PreviousFrameStartTime)
        );

        internal void Update(float frameDuration) => Update(frameDuration, TimeSpan.FromSeconds(frameDuration));

        internal void Update(float frameDuration, TimeSpan fixedElapsed) {
            ElapsedUpdateTime += frameDuration;
            if (UpdatesPerFrame <= 0) {
                m_fixedUpdates.Suspend();
                return;
            }
            bool useFixedBodyPhysics = false;
            for (int i = 0; i < UpdatesPerFrame; i++) {
                m_subsystemTime.NextFrame();
                TimeSpan? fixedTime = null;
                if (i == 0) {
                    // 固定时序只使用一次真实帧时长，睡眠继续执行原有加速更新。
                    bool sleeping = m_subsystemTime.AreAllLivingPlayersSleeping;
                    float factor = m_subsystemTime.GameTimeFactor;
                    useFixedBodyPhysics = !sleeping && IsLocalBodySimulation();
                    if (factor > 0f && !sleeping) {
                        fixedTime = fixedElapsed * factor;
                    }
                    else {
                        m_fixedUpdates.Suspend();
                    }
                }
                UpdateInternal(fixedTime, useFixedBodyPhysics);
            }
        }

        public virtual void UpdateFixedStep(float dt) {
            float elapsed = Math.Max(dt, 0f);
            ElapsedUpdateTime += elapsed;
            m_subsystemTime.NextFixedFrame(elapsed);
            UpdateInternal(TimeSpan.FromSeconds(elapsed), IsLocalBodySimulation());
        }

        static bool IsLocalBodySimulation() => !GameManager.IsNetworkProject
            && !NetworkManager.IsClientRunning && !NetworkManager.IsServerRunning;

        private void UpdateInternal(TimeSpan? fixedElapsed, bool useFixedBodyPhysics) {
            UpdateTick++;
            if (m_useFixedBodyPhysics.HasValue && m_useFixedBodyPhysics.Value != useFixedBodyPhysics) {
                m_fixedUpdates.Suspend();
            }
            m_useFixedBodyPhysics = useFixedBodyPhysics;
            bool orderChanged = ApplyPendingUpdateableChanges();
            foreach (KeyValuePair<IUpdateable, UpdateableInfo> updateable in m_updateables) {
                float updateOrder = updateable.Key.FloatUpdateOrder;
                if (!updateOrder.Equals(updateable.Value.FloatUpdateOrder)) {
                    orderChanged = true;
                    updateable.Value.FloatUpdateOrder = updateOrder;
                }
            }
            if (orderChanged) {
                m_sortedUpdateables.Clear();
                foreach (IUpdateable key in m_updateables.Keys) {
                    m_sortedUpdateables.Add(key);
                }
                m_sortedUpdateables.Sort((u1, u2) => {
                    UpdateableInfo i1 = m_updateables[u1];
                    UpdateableInfo i2 = m_updateables[u2];
                    int order = i1.FloatUpdateOrder.CompareTo(i2.FloatUpdateOrder);
                    if (order != 0) {
                        return order;
                    }
                    int num2 = string.Compare(u1.GetType().Name, u2.GetType().Name, StringComparison.Ordinal);
                    if (num2 != 0) {
                        return num2;
                    }
                    return i1.Sequence.CompareTo(i2.Sequence);
                });
                m_fixedUpdatePhase = m_sortedUpdateables.FindIndex(updateable =>
                    m_updateables[updateable].FloatUpdateOrder >= (float)UpdateOrder.CreatureModels);
                if (m_fixedUpdatePhase < 0) {
                    m_fixedUpdatePhase = m_sortedUpdateables.Count;
                }
            }
            float dt = m_subsystemTime.GameTimeDelta;
            if (UpdateTimeDebug) {
                m_debugStopwatch.Start();
            }
            for (int index = 0; index < m_sortedUpdateables.Count; index++) {
                if (fixedElapsed.HasValue && index == m_fixedUpdatePhase) {
                    // 先让行为和移动组件发布指令，再推进身体，最后更新模型和相机。
                    m_fixedUpdates.Update(fixedElapsed.Value);
                    fixedElapsed = null;
                }
                IUpdateable sortedUpdateable = m_sortedUpdateables[index];
                if ((useFixedBodyPhysics && sortedUpdateable is ComponentBody) || ShouldSkipUpdate(sortedUpdateable, dt)) {
                    continue;
                }
                long ticks = UpdateTimeDebug ? m_debugStopwatch.ElapsedTicks : 0;
                try {
                    lock (sortedUpdateable) {
                        sortedUpdateable.Update(dt);
                    }
                }
                catch (Exception e) {
                    Log.Error($"SubsystemUpdate: Updateable [{sortedUpdateable.GetType().ToString()}] Update failed. {e}");
                }
                finally {
                    if (UpdateTimeDebug) {
                        Type type = sortedUpdateable.GetType();
                        long ticksCosted = m_debugStopwatch.ElapsedTicks - ticks;
                        if (!m_debugInfos.TryGetValue(type, out DebugInfo info)) {
                            info = new DebugInfo();
                            m_debugInfos.Add(type, info);
                        }
                        info.Counter++;
                        info.TotalTicksCosted += ticksCosted;
                        if (ticksCosted > info.MaxTicksCosted1) {
                            info.MaxTicksCosted1 = ticksCosted;
                        }
                        else if (ticksCosted > info.MaxTicksCosted2) {
                            info.MaxTicksCosted2 = ticksCosted;
                        }
                    }
                }
            }
            if (fixedElapsed.HasValue) {
                m_fixedUpdates.Update(fixedElapsed.Value);
            }
            if (UpdateTimeDebug) {
                m_debugStopwatch.Reset();
            }
            ModsManager.HookAction(
                "SubsystemUpdate",
                loader => {
#pragma warning disable CS0618
                    loader.SubsystemUpdate(dt);
#pragma warning restore CS0618
                    loader.SubsystemUpdate(this, dt);
                    return false;
                }
            );
        }

        void UpdateFixedParticipant(IFixedUpdateable updateable, float dt) {
            if (updateable is ComponentBody body) {
                if (m_useFixedBodyPhysics == true && !ShouldSkipUpdate(body, dt)) {
                    lock (body) {
                        body.UpdateFixedPhysics(dt, m_fixedUpdates.Tick, m_fixedUpdates.SimulationSeconds);
                    }
                }
            }
            else {
                updateable.UpdateFixed(dt);
            }
        }

        bool ShouldSkipUpdate(IUpdateable updateable, float dt) {
            bool skipVanilla = false;
            ModsManager.HookAction(
                "OnIUpdateableUpdate",
                loader => {
                    loader.OnIUpdateableUpdate(this, updateable, dt, out bool skip);
                    skipVanilla |= skip;
                    return false;
                }
            );
            return skipVanilla;
        }

        bool ApplyPendingUpdateableChanges() {
            lock (m_toAddOrRemove) {
                if (m_toAddOrRemove.Count == 0) {
                    return false;
                }
                m_pendingUpdateableChanges.AddRange(m_toAddOrRemove);
                m_toAddOrRemove.Clear();
            }

            bool orderChanged = false;
            try {
                // 回调产生的新变更留到下一次更新，避免修改正在遍历的队列。
                foreach ((IUpdateable updateable, bool add) in m_pendingUpdateableChanges) {
                    bool skipVanilla = false;
                    ModsManager.HookAction("OnIUpdateableAddOrRemove", loader => {
                        loader.OnIUpdateableAddOrRemove(this, updateable, add, skipVanilla, out bool skip);
                        skipVanilla |= skip;
                        return false;
                    });
                    if (skipVanilla) {
                        continue;
                    }
                    if (add) {
                        if (!m_updateables.ContainsKey(updateable)) {
                            m_updateables.Add(updateable, new UpdateableInfo {
                                FloatUpdateOrder = updateable.FloatUpdateOrder,
                                Sequence = m_nextUpdateableSequence++
                            });
                            orderChanged = true;
                        }
                    }
                    else {
                        orderChanged |= m_updateables.Remove(updateable);
                    }
                }
            }
            finally {
                m_pendingUpdateableChanges.Clear();
            }
            return orderChanged;
        }

        public void AddUpdateable(IUpdateable updateable) {
            lock (m_toAddOrRemove) {
                m_toAddOrRemove[updateable] = true;
            }
        }

        public void RemoveUpdateable(IUpdateable updateable) {
            lock (m_toAddOrRemove) {
                m_toAddOrRemove[updateable] = false;
            }
        }

        public void AddFixedUpdateable(IFixedUpdateable updateable) => m_fixedUpdates.QueueChange(updateable, true);

        public void RemoveFixedUpdateable(IFixedUpdateable updateable) => m_fixedUpdates.QueueChange(updateable, false);

        public override void BindDependencies() => m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);

        public override void Load(ValuesDictionary valuesDictionary) {
            foreach (IUpdateable item in Project.FindSubsystems<IUpdateable>()) {
                AddUpdateable(item);
            }
            foreach (IFixedUpdateable item in Project.FindSubsystems<IFixedUpdateable>()) {
                AddFixedUpdateable(item);
            }
            UpdatesPerFrame = 1;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            if (UpdateTimeDebug) {
                int maxTypeNameLength = 1;
                if (m_debugInfos.Keys.Count > 0) {
                    maxTypeNameLength = m_debugInfos.Keys.Max(type => type.FullName?.Length ?? 0) + 1;
                }
                StringBuilder stringBuilder = new();
                stringBuilder.AppendLine("====== SubsystemUpdate Performance Analyze ======");
                stringBuilder.Append("TypeName".PadRight(maxTypeNameLength));
                stringBuilder.Append("    Counter   TotalTime AverageTime    MaxTime1    MaxTime2");
                foreach ((Type type, DebugInfo info) in m_debugInfos.OrderByDescending(pair => pair.Value.TotalTicksCosted)) {
                    stringBuilder.AppendLine();
                    stringBuilder.Append(type.FullName?.PadRight(maxTypeNameLength));
                    stringBuilder.Append(info.Counter.ToString().PadLeft(11));
                    stringBuilder.Append($"{(float)info.TotalTicksCosted / Stopwatch.Frequency * 1000:F}ms".PadLeft(12));
                    stringBuilder.Append($"{(float)info.TotalTicksCosted / info.Counter / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                    stringBuilder.Append($"{(float)info.MaxTicksCosted1 / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                    stringBuilder.Append($"{(float)info.MaxTicksCosted2 / Stopwatch.Frequency * 1000000f:F}μs".PadLeft(12));
                }
                Log.Information(stringBuilder.ToString());
                m_debugInfos.Clear();
            }
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (IUpdateable item in entity.FindComponents<IUpdateable>()) {
                AddUpdateable(item);
            }
            foreach (IFixedUpdateable item in entity.FindComponents<IFixedUpdateable>()) {
                AddFixedUpdateable(item);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (IUpdateable item in entity.FindComponents<IUpdateable>()) {
                RemoveUpdateable(item);
            }
            foreach (IFixedUpdateable item in entity.FindComponents<IFixedUpdateable>()) {
                RemoveFixedUpdateable(item);
            }
        }
    }

    [SubsystemTemplate("Postprocessor")]
    public class SubsystemPostprocessor : Subsystem { }
}
