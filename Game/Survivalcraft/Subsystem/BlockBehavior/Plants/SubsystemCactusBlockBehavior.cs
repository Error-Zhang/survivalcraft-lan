using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("CactusBlockBehavior")]
    public class SubsystemCactusBlockBehavior : SubsystemPollableBlockBehavior, IUpdateable {
        public SubsystemTime m_subsystemTime;

        readonly Dictionary<Point3, long> m_pendingGrowth = [];

        public SubsystemGameInfo m_subsystemGameInfo;

        public Random m_random = new();

        public int m_sandBlockIndex;

        public int m_cactusBlockIndex;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            Point3 cell = new(x, y, z);
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            if (updater.TryGetResidentCell(cell - Point3.UnitY, out long below)
                && Terrain.ExtractContents(below) != m_sandBlockIndex
                && Terrain.ExtractContents(below) != m_cactusBlockIndex
                && updater.TryGetResidentCell(cell, out long cactus)
                && Terrain.ExtractContents(cactus) == m_cactusBlockIndex) {
                SubsystemTerrain.TryDestroyCell(0, cell, 0, noDrop: false, noParticleSystem: false, expectedValue: cactus);
            }
        }

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            if (m_subsystemGameInfo.WorldSettings.EnvironmentRules.EnvironmentBehaviorMode != 0) {
                return;
            }
            Point3 cell = new(x, y, z);
            if (CanGrow(cell, out long target) == true && Terrain.ExtractLight(target) >= 12 && m_random.Float(0f, 1f) < 0.25f) {
                m_pendingGrowth[cell] = target;
            }
        }

        public void Update(float dt) {
            if (m_pendingGrowth.Count == 0 || !m_subsystemTime.PeriodicGameTimeEvent(20.0, 0.0)) {
                return;
            }
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            foreach ((Point3 source, long expectedTarget) in m_pendingGrowth) {
                if (!updater.TryGetResidentCell(source, out long cactus)) {
                    continue;
                }
                if (Terrain.ExtractContents(cactus) == m_cactusBlockIndex) {
                    // 来源、目标或支撑暂未驻留时，等下一个生长节拍重查。
                    bool? canGrow = CanGrow(source, out long target);
                    if (!canGrow.HasValue) {
                        continue;
                    }
                    Point3 destination = source + Point3.UnitY;
                    if (canGrow.Value && Terrain.ReplaceLight(target, 0) == Terrain.ReplaceLight(expectedTarget, 0)
                        && !SubsystemTerrain.TryChangeCell(destination, Terrain.MakeBlockValue(m_cactusBlockIndex), expectedValue: target)
                        && !updater.TryGetResidentCell(destination, out _)) {
                        continue;
                    }
                }
                m_pendingGrowth.Remove(source);
            }
        }

        bool? CanGrow(Point3 cell, out long targetValue) {
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            if (!updater.TryGetResidentCell(cell + Point3.UnitY, out targetValue)) {
                return null;
            }
            if (Terrain.ExtractContents(targetValue) != BuiltInBlocks.Air) {
                return false;
            }
            if (!updater.TryGetResidentCell(cell - Point3.UnitY, out long below)) {
                return null;
            }
            if (Terrain.ExtractContents(below) != m_cactusBlockIndex) {
                return Terrain.ExtractContents(below) == m_sandBlockIndex;
            }
            return updater.TryGetResidentCell(new Point3(cell.X, cell.Y - 2, cell.Z), out long lower)
                ? Terrain.ExtractContents(lower) != m_cactusBlockIndex
                : null;
        }

        public override void OnCollide(CellFace cellFace, float velocity, ComponentBody componentBody) {
            ComponentHealth componentHealth = componentBody.Entity.FindComponent<ComponentHealth>();
            if (componentHealth != null) {
                componentHealth.OnSpiked(
                    this,
                    0.1f / componentHealth.SpikeResilience * MathF.Abs(velocity),
                    cellFace,
                    velocity,
                    componentBody,
                    LanguageControl.Get("OtherCauseOfDeath", "Cactus")
                );
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_sandBlockIndex = Registry.GetBlockIndex<SandBlock>();
            m_cactusBlockIndex = Registry.GetBlockIndex<CactusBlock>();
            base.Load(valuesDictionary);
        }
    }
}
