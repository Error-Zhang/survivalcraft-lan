using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("SoilBlockBehavior")]
    public class SubsystemSoilBlockBehavior : SubsystemPollableBlockBehavior, IUpdateable {
        static ReadOnlySpan<int> HydrationFaces => [3, 1, 2, 0, 5, 4];

        public SubsystemTime m_subsystemTime;

        public Random m_random = new();

        readonly Dictionary<Point3, bool> m_toDegrade = [];

        readonly Dictionary<Point3, bool> m_toHydrate = [];
        readonly List<Point3> m_completedDegrade = [];
        readonly List<Point3> m_completedHydrate = [];

        internal void QueueDegradeForTesting(Point3 cell) => m_toDegrade[cell] = true;

        internal void QueueHydrateForTesting(Point3 cell, bool expectedHydration) => m_toHydrate[cell] = expectedHydration;

        internal bool HasQueuedDegradeForTesting(Point3 cell) => m_toDegrade.ContainsKey(cell);

        internal bool TryGetQueuedHydrationForTesting(Point3 cell, out bool expectedHydration) =>
            m_toHydrate.TryGetValue(cell, out expectedHydration);

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override void OnCollide(CellFace cellFace, float velocity, ComponentBody componentBody) {
            if (componentBody.Mass > 20f
                && !componentBody.IsCrouching) {
                Vector3 velocity2 = componentBody.Velocity;
                if (velocity2.Y < -3f
                    || (velocity2.Y < 0f && m_random.Float(0f, 1f) < 1.5f * m_subsystemTime.GameTimeDelta && velocity2.LengthSquared() > 1f)) {
                    m_toDegrade[cellFace.Point] = true;
                }
            }
        }

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            Point3 cell = new(x, y, z);
            bool hydration = SoilBlock.GetHydration(Terrain.ExtractData(value));
            if (FindHydration(cell, 3) is bool determined && determined != hydration) {
                m_toHydrate[cell] = determined;
            }
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            Point3 cell = new(x, y, z);
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            if (updater.TryGetResidentCell(cell + Point3.UnitY, out long above)
                && DegradesSoilIfOnTopOfIt(above)
                && updater.TryGetResidentCell(cell, out long soil)
                && Terrain.ExtractContents(soil) == Registry.BuiltIn.Soil) {
                SubsystemTerrain.TryChangeCell(cell, Terrain.ReplaceContents(soil, Registry.BuiltIn.Dirt), expectedValue: soil);
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
        }

        public virtual void Update(float dt) {
            TerrainUpdater updater = SubsystemTerrain.TerrainUpdater;
            if (m_subsystemTime.PeriodicGameTimeEvent(2.5, 0.0)) {
                m_completedDegrade.Clear();
                foreach (Point3 cell in m_toDegrade.Keys) {
                    if (!updater.TryGetResidentCell(cell, out long soil)) {
                        continue;
                    }
                    if (Terrain.ExtractContents(soil) == Registry.BuiltIn.Soil
                        && !SubsystemTerrain.TryChangeCell(cell, Terrain.ReplaceContents(soil, Registry.BuiltIn.Dirt), expectedValue: soil)
                        && !updater.TryGetResidentCell(cell, out _)) {
                        continue;
                    }
                    m_completedDegrade.Add(cell);
                }
                foreach (Point3 cell in m_completedDegrade) {
                    m_toDegrade.Remove(cell);
                }
            }
            if (m_subsystemTime.PeriodicGameTimeEvent(10.0, 0.0)) {
                m_completedHydrate.Clear();
                foreach ((Point3 cell, bool expectedHydration) in m_toHydrate) {
                    if (!updater.TryGetResidentCell(cell, out long soil)) {
                        continue;
                    }
                    if (Terrain.ExtractContents(soil) == Registry.BuiltIn.Soil) {
                        if (FindHydration(cell, 3) is not bool hydration) {
                            continue;
                        }
                        if (hydration == expectedHydration) {
                            int data = SoilBlock.SetHydration(Terrain.ExtractData(soil), hydration);
                            if (!SubsystemTerrain.TryChangeCell(cell, Terrain.ReplaceData(soil, data), expectedValue: soil)
                                && !updater.TryGetResidentCell(cell, out _)) {
                                continue;
                            }
                        }
                    }
                    m_completedHydrate.Add(cell);
                }
                foreach (Point3 cell in m_completedHydrate) {
                    m_toHydrate.Remove(cell);
                }
            }
        }

        public bool DegradesSoilIfOnTopOfIt(long value) {
            int num = Terrain.ExtractContents(value);
            Block block = Registry.Blocks[num];
            if (!block.IsFaceTransparent(SubsystemTerrain, 5, value)) {
                return block.IsCollidable_(value);
            }
            return false;
        }

        public bool DetermineHydration(int x, int y, int z, int steps) => FindHydration(new Point3(x, y, z), steps) == true;

        public bool DetermineHydrationHelper(int x, int y, int z, int steps) => ReadHydrationPath(new Point3(x, y, z), steps) == true;

        bool? FindHydration(Point3 cell, int steps) {
            if (steps <= 0 || cell.Y is <= 0 or >= TerrainColumn.Height - 2) {
                return false;
            }
            bool missingSection = false;
            ReadOnlySpan<int> faces = HydrationFaces;
            int directions = steps >= 2 ? faces.Length : 4;
            for (int i = 0; i < directions; i++) {
                if (!new CellFace(cell, faces[i]).TryGetAdjacentPoint(out Point3 neighbor)) {
                    continue;
                }
                bool? hydrated = ReadHydrationPath(neighbor, steps - (i < 4 ? 1 : 2));
                if (hydrated == true) {
                    return true;
                }
                missingSection |= !hydrated.HasValue;
            }
            // 还有未加载的传播路径时，只有已找到水源才能确定结果。
            return missingSection ? null : false;
        }

        bool? ReadHydrationPath(Point3 cell, int steps) {
            if (!SubsystemTerrain.TerrainUpdater.TryGetResidentCell(cell, out long value)) {
                return null;
            }
            int contents = Terrain.ExtractContents(value);
            BuiltInBlocks.Indices blocks = Registry.BuiltIn;
            if (contents == blocks.Water) {
                return true;
            }
            if (contents == blocks.Dirt || contents == blocks.Soil && SoilBlock.GetHydration(Terrain.ExtractData(value))) {
                return FindHydration(cell, steps);
            }
            return false;
        }
    }
}
