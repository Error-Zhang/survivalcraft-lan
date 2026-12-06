using Engine;

namespace Game;

sealed class FixedUpdateScheduler(Action<IFixedUpdateable, float> updateParticipant) {
    readonly record struct Entry(float Order, long Sequence);

    public const int StepsPerSecond = 60;
    readonly FixedStepClock m_clock = new(StepsPerSecond, maxStepsPerFrame: 4, maxPendingSteps: 8);
    readonly object m_changeLock = new();
    readonly Dictionary<IFixedUpdateable, Entry> m_entries = [];
    readonly List<IFixedUpdateable> m_sorted = [];
    Dictionary<IFixedUpdateable, bool> m_pending = [];
    Dictionary<IFixedUpdateable, bool> m_processing = [];
    long m_nextSequence;
    long? m_interpolationResetTick;

    public long Tick => m_clock.StepIndex;
    public double SimulationSeconds => m_clock.SimulationSeconds;
    public double InterpolationAlpha => m_interpolationResetTick == Tick ? 1d : m_clock.InterpolationAlpha;
    public TimeSpan DroppedTime { get; private set; }

    public void QueueChange(IFixedUpdateable updateable, bool add) {
        lock (m_changeLock) {
            m_pending[updateable] = add;
        }
    }

    public void Suspend() {
        m_clock.ClearPendingTime();
        DroppedTime = TimeSpan.Zero;
        // 恢复后的第一步之前保持当前模拟位置，避免画面退回上一步。
        m_interpolationResetTick = Tick;
    }

    public void Update(TimeSpan elapsed) {
        DroppedTime = m_clock.BeginFrame(elapsed);
        float dt = (float)m_clock.StepSeconds;
        while (m_clock.TryAdvanceStep()) {
            SynchronizeUpdates();
            foreach (IFixedUpdateable updateable in m_sorted) {
                try {
                    updateParticipant(updateable, dt);
                }
                catch (Exception exception) {
                    Log.Error($"Fixed update failed for {updateable.GetType()}: {exception}");
                }
            }
        }
    }

    void SynchronizeUpdates() {
        bool sortRequired = ApplyPendingChanges();

        for (int i = 0; i < m_sorted.Count; i++) {
            IFixedUpdateable updateable = m_sorted[i];
            if (!m_entries.TryGetValue(updateable, out Entry entry)) {
                continue;
            }
            float order = updateable.FixedUpdateOrder;
            if (!order.Equals(entry.Order)) {
                m_entries[updateable] = entry with { Order = order };
                sortRequired = true;
            }
        }

        if (sortRequired) {
            m_sorted.Clear();
            m_sorted.AddRange(m_entries.Keys);
            m_sorted.Sort(Compare);
        }
    }

    bool ApplyPendingChanges() {
        lock (m_changeLock) {
            if (m_pending.Count == 0) {
                return false;
            }
            (m_pending, m_processing) = (m_processing, m_pending);
        }

        bool changed = false;
        try {
            // 固定步执行期间产生的增删留到下一步。
            foreach ((IFixedUpdateable updateable, bool add) in m_processing) {
                if (add) {
                    if (!m_entries.ContainsKey(updateable)) {
                        m_entries.Add(updateable, new Entry(updateable.FixedUpdateOrder, m_nextSequence++));
                        changed = true;
                    }
                }
                else {
                    changed |= m_entries.Remove(updateable);
                }
            }
        }
        finally {
            m_processing.Clear();
        }
        return changed;
    }

    int Compare(IFixedUpdateable first, IFixedUpdateable second) {
        Entry left = m_entries[first];
        Entry right = m_entries[second];
        int order = left.Order.CompareTo(right.Order);
        return order != 0 ? order : left.Sequence.CompareTo(right.Sequence);
    }
}
