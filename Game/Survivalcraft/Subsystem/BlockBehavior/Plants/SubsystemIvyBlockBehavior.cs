using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("IvyBlockBehavior")]
    public class SubsystemIvyBlockBehavior : SubsystemPollableBlockBehavior, IUpdateable {
        public SubsystemTime m_subsystemTime;

        public Random m_random = new();

        readonly Dictionary<Point3, long> m_toUpdate = [];
        readonly List<Point3> m_completedTargets = [];

        internal void QueueUpdateForTesting(Point3 target, long value) => m_toUpdate[target] = value;

        internal bool HasQueuedUpdateForTesting(Point3 target) => m_toUpdate.ContainsKey(target);

        internal bool HasQueuedUpdatesForTesting => m_toUpdate.Count > 0;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public virtual void Update(float dt) {
            if (m_subsystemTime.PeriodicGameTimeEvent(60.0, 0.0)) {
                TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
                m_completedTargets.Clear();
                foreach ((Point3 target, long ivy) in m_toUpdate) {
                    if (!updater.TryGetResidentCell(target, out long targetValue)) {
                        continue;
                    }
                    if (Terrain.ExtractContents(targetValue) == BuiltInBlocks.Air
                        && !SubsystemTerrain.TryChangeCell(target, ivy, expectedValue: targetValue)
                        && !updater.TryGetResidentCell(target, out _)) {
                        continue;
                    }
                    m_completedTargets.Add(target);
                }
                foreach (Point3 target in m_completedTargets) {
                    m_toUpdate.Remove(target);
                }
            }
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            Point3 cell = new(x, y, z);
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            if (!updater.TryGetResidentCell(cell, out long ivy) || Terrain.ExtractContents(ivy) != Registry.BuiltIn.Ivy) {
                return;
            }
            int face = IvyBlock.GetFace(Terrain.ExtractData(ivy));
            if (!updater.TryGetResidentCell(cell + Point3.UnitY, out long upper)
                || (Terrain.ExtractContents(upper) == Registry.BuiltIn.Ivy && IvyBlock.GetFace(Terrain.ExtractData(upper)) == face)) {
                return;
            }
            CellFace attachment = new(cell, face);
            if (attachment.TryGetAdjacentPoint(out Point3 side)) {
                if (!updater.TryGetResidentCell(side, out long support)
                    || Registry.Blocks[Terrain.ExtractContents(support)].IsCollidable_(support)) {
                    return;
                }
            }
            SubsystemTerrain.TryDestroyCell(0, cell, 0, noDrop: true, noParticleSystem: false, expectedValue: ivy);
        }

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            Point3 target = new(x, y - 1, z);
            if (m_random.Float(0f, 1f) < 0.5f
                && !IvyBlock.IsGrowthStopCell(x, y, z)
                && Terrain.WorldHeight.ContainsCell(target.Y)
                && SubsystemTerrain.TerrainUpdater.TryGetResidentCell(target, out long targetValue)
                && Terrain.ExtractContents(targetValue) == BuiltInBlocks.Air) {
                m_toUpdate[target] = value;
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
        }
    }
}
