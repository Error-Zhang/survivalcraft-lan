using Engine;

namespace Game;

public partial class SubsystemMovingBlocks {
    readonly record struct Registration(MovingBlockSet Set, long Sequence);

    readonly List<MovingBlockSet> m_movingBlockSets = [];
    readonly List<MovingBlockSet> m_removing = [];
    readonly List<Registration> m_updateSnapshot = [];
    readonly List<Registration> m_pendingStops = [];
    long m_nextRegistration;
    bool m_updating;
    bool m_snapshotDirty;
    bool m_disposed;

    Func<ModLoader, bool> m_updateHook;
    Func<ModLoader, bool> m_networkStopHook;
    Registration m_hookRegistration;
    bool m_skipVanilla;

    public SubsystemMovingBlocks() => ActiveMovingBlockSets = m_movingBlockSets.AsReadOnly();

    public IReadOnlyList<MovingBlockSet> ActiveMovingBlockSets { get; }

    internal bool RegisterMovingBlockSet(MovingBlockSet set) {
        ObjectDisposedException.ThrowIf(m_disposed, this);
        if (set.IsRegistered) {
            return false;
        }

        // 已经进入退场绘制的旧登记，在同一实例被重用时不再绘制或释放。
        if (set.RegistrationOwner is SubsystemMovingBlocks previousOwner) {
            RemoveFromList(previousOwner.m_removing, set);
        }
        set.RegistrationOwner = this;
        set.IsRegistered = true;
        set.RegistrationSequence = ++m_nextRegistration;
        m_movingBlockSets.Add(set);
        InvalidateUpdateSnapshot();
        return true;
    }

    static void RemoveFromList(List<MovingBlockSet> sets, MovingBlockSet set) {
        for (int index = 0; index < sets.Count; index++) {
            if (ReferenceEquals(sets[index], set)) {
                sets.RemoveAt(index);
                return;
            }
        }
    }

    bool IsCurrent(in Registration registration) => registration.Set.IsRegistered
        && registration.Set.RegistrationOwner == this && registration.Set.RegistrationSequence == registration.Sequence;

    void InvalidateUpdateSnapshot() {
        m_snapshotDirty = true;
        if (!m_updating) {
            m_updateSnapshot.Clear();
        }
    }

    public virtual void Update(float dt) {
        if (m_updating || m_disposed) {
            return;
        }
        if (m_snapshotDirty) {
            foreach (MovingBlockSet set in m_movingBlockSets) {
                m_updateSnapshot.Add(new Registration(set, set.RegistrationSequence));
            }
            m_snapshotDirty = false;
        }

        m_canGenerateGeometry = true;
        m_updating = true;
        try {
            foreach (Registration registration in m_updateSnapshot) {
                MovingBlockSet set = registration.Set;
                if (!IsCurrent(registration) || set.Stop || RunUpdateHook(registration)
                    || !IsCurrent(registration) || set.Stop) {
                    continue;
                }
                if (AdvanceMovingBlockSet(registration)) {
                    m_pendingStops.Add(registration);
                }
            }
            foreach (Registration registration in m_pendingStops) {
                DispatchStopped(registration);
            }
            if (!NetworkManager.IsClientRunning) {
                foreach (Registration registration in m_pendingStops) {
                    if (IsCurrent(registration)) {
                        DoStop(registration.Set);
                        m_hookRegistration = registration;
                        try {
                            ModsManager.HookAction(nameof(ModLoader.OnNetworkMovingBlockRemoved), m_networkStopHook ??= InvokeNetworkStopHook);
                        }
                        finally {
                            m_hookRegistration = default;
                        }
                    }
                }
            }
        }
        finally {
            m_pendingStops.Clear();
            m_updating = false;
            if (m_snapshotDirty) {
                m_updateSnapshot.Clear();
            }
        }
    }

    bool RunUpdateHook(in Registration registration) {
        m_skipVanilla = false;
        m_hookRegistration = registration;
        try {
            ModsManager.HookAction(nameof(ModLoader.OnMovingBlockSetUpdate), m_updateHook ??= InvokeUpdateHook);
            return m_skipVanilla;
        }
        finally {
            m_hookRegistration = default;
        }
    }

    bool InvokeUpdateHook(ModLoader loader) {
        if (!IsCurrent(m_hookRegistration)) {
            return true;
        }
        loader.OnMovingBlockSetUpdate(m_hookRegistration.Set, this, m_skipVanilla, out bool skipVanilla);
        m_skipVanilla |= skipVanilla;
        return !IsCurrent(m_hookRegistration);
    }

    bool InvokeNetworkStopHook(ModLoader loader) {
        if (!IsCurrent(m_hookRegistration)) {
            return true;
        }
        loader.OnNetworkMovingBlockRemoved(m_hookRegistration.Set, true);
        return !IsCurrent(m_hookRegistration);
    }

    void DispatchStopped(in Registration registration) {
        foreach (Action<IMovingBlockSet> handler in Delegate.EnumerateInvocationList(Stopped)) {
            if (!IsCurrent(registration)) {
                return;
            }
            try {
                handler(registration.Set);
            }
            catch (Exception error) {
                Log.Error($"移动方块组 {registration.Set.Id} 的停止回调 {handler.Method.Name} 失败：{error}");
            }
        }
    }

    bool AdvanceMovingBlockSet(in Registration registration) {
        MovingBlockSet movingBlockSet = registration.Set;
        TerrainColumn column = m_subsystemTerrain.Terrain.GetColumnAtCell(
            Terrain.ToCell(movingBlockSet.Position.X),
            Terrain.ToCell(movingBlockSet.Position.Z)
        );
        bool usesSectionStreaming = movingBlockSet.Blocks.Count > 0
            && (NetworkManager.IsClientRunning || column?.UsesLocalSectionStreaming == true);
        if (column == null || (!usesSectionStreaming && column.State <= TerrainColumnState.InvalidContents4)) {
            return false;
        }
        float gameTimeDelta = m_subsystemTime.GameTimeDelta;
        float speed = movingBlockSet.Speed + movingBlockSet.Acceleration * gameTimeDelta;
        if (movingBlockSet.Drag != 0f) {
            speed *= MathF.Pow(1f - movingBlockSet.Drag, gameTimeDelta);
        }
        float distanceFromStart = Vector3.Distance(movingBlockSet.StartPosition, movingBlockSet.Position);
        float distanceToTarget = Vector3.Distance(movingBlockSet.TargetPosition, movingBlockSet.Position);
        float startFactor = movingBlockSet.Smoothness.X > 0f
            ? MathUtils.Saturate((MathF.Sqrt(distanceFromStart) + 0.05f) / movingBlockSet.Smoothness.X)
            : 1f;
        float endFactor = movingBlockSet.Smoothness.Y > 0f
            ? MathUtils.Saturate((distanceToTarget + 0.05f) / movingBlockSet.Smoothness.Y)
            : 1f;
        Vector3 targetOffset = movingBlockSet.TargetPosition - movingBlockSet.Position;
        Vector3 direction = distanceToTarget > 0f ? targetOffset / distanceToTarget : Vector3.Zero;
        float maxStepSpeed = gameTimeDelta > 0f ? 0.95f / gameTimeDelta : 0f;
        float stepSpeed = MathUtils.Min(speed * (startFactor * endFactor), maxStepSpeed);
        bool reachedTarget = stepSpeed * gameTimeDelta >= distanceToTarget;
        Vector3 velocity = reachedTarget ? Vector3.Zero : stepSpeed / distanceToTarget * targetOffset;
        Vector3 nextPosition = reachedTarget ? movingBlockSet.TargetPosition : movingBlockSet.Position + velocity * gameTimeDelta;
        if (usesSectionStreaming) {
            BoundingBox sweptBounds = movingBlockSet.BoundingBox(false).Sweep(nextPosition - movingBlockSet.Position);
            // 地形碰撞不访问上边界所在的格子。刚好贴着分段边界时无需加载另一侧。
            sweptBounds.Max = new Vector3(
                float.BitDecrement(sweptBounds.Max.X),
                float.BitDecrement(sweptBounds.Max.Y),
                float.BitDecrement(sweptBounds.Max.Z));
            if (!m_subsystemTerrain.TerrainUpdater.AreCollisionSectionsLoaded(sweptBounds)) {
                movingBlockSet.CurrentVelocity = Vector3.Zero;
                return false;
            }
        }
        movingBlockSet.Speed = speed;
        movingBlockSet.CurrentVelocity = velocity;
        movingBlockSet.Position = nextPosition;
        movingBlockSet.Stop = false;
        MovingBlocksCollision(movingBlockSet);
        TerrainCollision(movingBlockSet);
        if (!IsCurrent(registration)) {
            return false;
        }
        if (movingBlockSet.Stop) {
            if (direction.X < 0f) {
                movingBlockSet.Position.X = MathF.Ceiling(movingBlockSet.Position.X);
            }
            else if (direction.X > 0f) {
                movingBlockSet.Position.X = MathF.Floor(movingBlockSet.Position.X);
            }
            if (direction.Y < 0f) {
                movingBlockSet.Position.Y = MathF.Ceiling(movingBlockSet.Position.Y);
            }
            else if (direction.Y > 0f) {
                movingBlockSet.Position.Y = MathF.Floor(movingBlockSet.Position.Y);
            }
            if (direction.Z < 0f) {
                movingBlockSet.Position.Z = MathF.Ceiling(movingBlockSet.Position.Z);
            }
            else if (direction.Z > 0f) {
                movingBlockSet.Position.Z = MathF.Floor(movingBlockSet.Position.Z);
            }
        }
        return movingBlockSet.Stop || reachedTarget;
    }
}
