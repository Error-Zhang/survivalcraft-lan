using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("CellChangeQueue")]
    public class SubsystemCellChangeQueue : Subsystem, IUpdateable {
        const int BatchSize = 10_000;

        readonly record struct CellChange(long Value, long RequiredValue, long Sequence);

        public SubsystemTime m_subsystemTime;

        public SubsystemTerrain m_subsystemTerrain;

        readonly Dictionary<Point3, CellChange> m_pending = [];
        readonly Queue<Point3> m_order = new();
        long m_sequence;
        int m_newSinceBatch;
        bool m_applying;

        internal int PendingCount => m_pending.Count;

        UpdateOrder IUpdateable.UpdateOrder => UpdateOrder.Default;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
        }

        public void QueueCellChange(int x, int y, int z, long value, bool applyImmediately = false) {
            Point3 cell = new(x, y, z);
            if (!m_subsystemTerrain.Terrain.IsCellValid(cell)) {
                return;
            }

            // 未知内容不能当作空气。该格已有待办任务时可继续使用它的预期值。
            if (!m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(cell, out long requiredValue)) {
                if (m_pending.TryGetValue(cell, out CellChange pending)) {
                    m_pending[cell] = pending with { Value = value, Sequence = ++m_sequence };
                }
                return;
            }

            CellChange change = new(value, requiredValue, ++m_sequence);
            if (!applyImmediately || m_applying) {
                AddPendingChange(cell, change);
            }
            else {
                ApplyImmediateChange(cell, change);
            }
            if (m_newSinceBatch >= BatchSize) {
                ApplyCellChanges();
            }
        }

        void ApplyImmediateChange(Point3 cell, CellChange change) {
            m_applying = true;
            try {
                if (m_subsystemTerrain.TryChangeCell(cell, change.Value, expectedValue: change.RequiredValue)) {
                    return;
                }
                if (!m_subsystemTerrain.TerrainUpdater.TryGetResidentCell(cell, out _)) {
                    AddPendingChange(cell, change);
                }
            }
            finally {
                m_applying = false;
            }
        }

        void AddPendingChange(Point3 cell, CellChange change) {
            if (m_pending.TryAdd(cell, change)) {
                m_order.Enqueue(cell);
                m_newSinceBatch++;
            }
            else if (m_pending[cell].Sequence < change.Sequence) {
                m_pending[cell] = change;
            }
        }

        void IUpdateable.Update(float dt) {
            if (m_subsystemTime.PeriodicGameTimeEvent(20.0, 0.0)) {
                ApplyCellChanges();
            }
        }

        internal void ApplyCellChanges() {
            if (m_applying || m_order.Count == 0) {
                return;
            }

            m_applying = true;
            m_newSinceBatch = 0;
            long lastSequence = m_sequence;
            int count = Math.Min(m_order.Count, BatchSize);
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            try {
                for (int index = 0; index < count; index++) {
                    Point3 cell = m_order.Dequeue();
                    CellChange change = m_pending[cell];
                    // 回调追加或替换的任务留到下一批。未驻留任务排到队尾，避免挡住其它区段。
                    if (change.Sequence > lastSequence || !updater.TryGetResidentCell(cell, out long current)) {
                        m_order.Enqueue(cell);
                        continue;
                    }

                    m_pending.Remove(cell);
                    if (Terrain.ReplaceLight(current, 0) != Terrain.ReplaceLight(change.RequiredValue, 0)) {
                        continue;
                    }
                    if (!m_subsystemTerrain.TryChangeCell(cell, change.Value, expectedValue: change.RequiredValue)
                        && !updater.TryGetResidentCell(cell, out _) && m_pending.TryAdd(cell, change)) {
                        m_order.Enqueue(cell);
                    }
                }
            }
            finally {
                m_applying = false;
            }
        }
    }
}
