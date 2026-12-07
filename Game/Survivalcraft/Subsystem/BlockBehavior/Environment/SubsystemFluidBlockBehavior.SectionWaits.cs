using Engine;
using Engine.Voxels;

namespace Game;

public abstract partial class SubsystemFluidBlockBehavior {
    readonly Dictionary<Point3, HashSet<Point3>> m_waitingBySection = [];
    readonly Dictionary<Point3, Point3> m_fluidDependencyByCell = [];
    readonly List<Point3> m_inactiveFluidWaiters = [];
    readonly HashSet<Point3> m_fluidTopsToRefresh = [];
    double m_nextFluidWaitCleanup;

    void WaitForFluidSection(Point3 cell, Point3 section) {
        if (m_fluidDependencyByCell.TryGetValue(cell, out Point3 current) && current == section) {
            return;
        }

        ForgetFluidWaiter(cell);
        if (!m_waitingBySection.TryGetValue(section, out HashSet<Point3> waiters)) {
            m_waitingBySection.Add(section, waiters = []);
        }
        waiters.Add(cell);
        m_fluidDependencyByCell.Add(cell, section);
    }

    void ForgetFluidWaiter(Point3 cell) {
        if (m_fluidDependencyByCell.Remove(cell, out Point3 section)) {
            HashSet<Point3> waiters = m_waitingBySection[section];
            waiters.Remove(cell);
            if (waiters.Count == 0) {
                m_waitingBySection.Remove(section);
            }
        }
    }

    void OnFluidSectionReady(Point3 section) {
        if (!m_waitingBySection.Remove(section, out HashSet<Point3> waiters)) {
            return;
        }

        foreach (Point3 cell in waiters) {
            m_fluidDependencyByCell.Remove(cell);
            m_fluidTopsToRefresh.Add(cell);
            m_toUpdate[cell] = true;
        }
    }

    void PruneFluidWaiters() {
        if (m_fluidDependencyByCell.Count == 0 || SubsystemTime == null || SubsystemTime.GameTime < m_nextFluidWaitCleanup) {
            return;
        }
        m_nextFluidWaitCleanup = SubsystemTime.GameTime + 30.0;
        if (SubsystemTerrain.TerrainUpdater is not TerrainUpdater updater) {
            return;
        }

        // 源区段已经卸载时，旧等待记录无需保留到目标区段就绪。
        foreach (Point3 cell in m_fluidDependencyByCell.Keys) {
            if (!updater.IsCollisionSectionLoaded(VoxelChunk.GetChunkCoordinates(cell))) {
                m_inactiveFluidWaiters.Add(cell);
            }
        }
        foreach (Point3 cell in m_inactiveFluidWaiters) {
            ForgetFluidWaiter(cell);
        }
        m_inactiveFluidWaiters.Clear();
    }

    public override void Dispose() {
        if (SubsystemTerrain != null) {
            SubsystemTerrain.SectionReady -= OnFluidSectionReady;
        }
        m_waitingBySection.Clear();
        m_fluidDependencyByCell.Clear();
        m_inactiveFluidWaiters.Clear();
        m_fluidTopsToRefresh.Clear();
        base.Dispose();
    }
}
