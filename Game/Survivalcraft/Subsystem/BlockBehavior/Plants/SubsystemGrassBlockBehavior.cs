using Engine;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("GrassBlockBehavior")]
    public class SubsystemGrassBlockBehavior : SubsystemPollableBlockBehavior, IUpdateable {
        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemTime m_subsystemTime;

        readonly Dictionary<Point3, long> m_toUpdate = [];

        internal void QueueUpdateForTesting(Point3 target, long value) => m_toUpdate[target] = value;

        internal bool HasQueuedUpdateForTesting(Point3 target) => m_toUpdate.ContainsKey(target);

        internal bool HasQueuedUpdatesForTesting => m_toUpdate.Count > 0;

        public Random m_random = new();

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            if (Terrain.ExtractData(value) != 0
                || m_subsystemGameInfo.WorldSettings.EnvironmentRules.EnvironmentBehaviorMode != 0) {
                return;
            }
            int num = Terrain.ExtractLight(SubsystemTerrain.Terrain.GetCellValue(x, y + 1, z));
            if (num == 0) {
                m_toUpdate[new Point3(x, y, z)] = Terrain.ReplaceContents(value, Registry.BuiltIn.Grass);
            }
            if (num < 13) {
                return;
            }
            for (int i = x - 1; i <= x + 1; i++) {
                for (int j = z - 1; j <= z + 1; j++) {
                    for (int k = y - 2; k <= y + 1; k++) {
                        long cellValue = SubsystemTerrain.Terrain.GetCellValue(i, k, j);
                        if (Terrain.ExtractContents(cellValue) != Registry.BuiltIn.Dirt) {
                            continue;
                        }
                        long cellValue2 = SubsystemTerrain.Terrain.GetCellValue(i, k + 1, j);
                        if (KillsGrassIfOnTopOfIt(cellValue2)
                            || Terrain.ExtractLight(cellValue2) < 13
                            || !(m_random.Float(0f, 1f) < 0.1f)) {
                            continue;
                        }
                        long num2 = Terrain.ReplaceContents(cellValue, Registry.BuiltIn.Grass);
                        m_toUpdate[new Point3(i, k, j)] = num2;
                        if (Terrain.ExtractContents(cellValue2) == BuiltInBlocks.Air) {
                            int temperature = SubsystemTerrain.Terrain.GetTemperature(i, j);
                            int humidity = SubsystemTerrain.Terrain.GetHumidity(i, j);
                            long num3 = PlantsManager.GenerateRandomPlantValue(m_random, num2, temperature, humidity, k + 1);
                            if (num3 != 0) {
                                m_toUpdate[new Point3(i, k + 1, j)] = num3;
                            }
                        }
                    }
                }
            }
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y + 1, z);
            if (Terrain.ExtractContents(cellValue) == Registry.BuiltIn.Snow) {
                long cellValueFast = SubsystemTerrain.Terrain.GetCellValueFast(x, y, z);
                cellValueFast = Terrain.ReplaceData(cellValueFast, 1);
                SubsystemTerrain.ChangeCell(x, y, z, cellValueFast);
            }
            else {
                long cellValueFast2 = SubsystemTerrain.Terrain.GetCellValueFast(x, y, z);
                cellValueFast2 = Terrain.ReplaceData(cellValueFast2, 0);
                SubsystemTerrain.ChangeCell(x, y, z, cellValueFast2);
            }
            if (KillsGrassIfOnTopOfIt(cellValue)) {
                SubsystemTerrain.ChangeCell(x, y, z, Terrain.MakeBlockValue(Registry.BuiltIn.Dirt, 0, 0));
            }
        }

        public override void OnExplosion(long value, int x, int y, int z, float damage) {
            BlockRegistrySnapshot registry = Registry;
            if (damage > registry.Blocks[registry.BuiltIn.Grass].Properties.Explosion.ExplosionResilience * m_random.Float(0f, 1f)) {
                SubsystemTerrain.ChangeCell(x, y, z, Terrain.MakeBlockValue(registry.BuiltIn.Dirt, 0, 0));
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            base.Load(valuesDictionary);
        }

        public virtual void Update(float dt) {
            if (m_subsystemTime.PeriodicGameTimeEvent(60.0, 0.0)) {
                foreach (KeyValuePair<Point3, long> item in m_toUpdate) {
                    if (Terrain.ExtractContents(item.Value) == Registry.BuiltIn.Grass) {
                        if (SubsystemTerrain.Terrain.GetCellContents(item.Key.X, item.Key.Y, item.Key.Z) != Registry.BuiltIn.Dirt) {
                            continue;
                        }
                    }
                    else {
                        int cellContents = SubsystemTerrain.Terrain.GetCellContents(item.Key.X, item.Key.Y - 1, item.Key.Z);
                        if ((cellContents != Registry.BuiltIn.Grass && cellContents != Registry.BuiltIn.Dirt)
                            || SubsystemTerrain.Terrain.GetCellContents(item.Key.X, item.Key.Y, item.Key.Z) != BuiltInBlocks.Air) {
                            continue;
                        }
                    }
                    SubsystemTerrain.ChangeCell(item.Key.X, item.Key.Y, item.Key.Z, item.Value);
                }
                m_toUpdate.Clear();
            }
        }

        public bool KillsGrassIfOnTopOfIt(long value) {
            int num = Terrain.ExtractContents(value);
            Block block = Registry.Blocks[num];
            if (!(block is FluidBlock)) {
                if (!block.IsFaceTransparent(SubsystemTerrain, 5, value)) {
                    return block.IsCollidable_(value);
                }
                return false;
            }
            return true;
        }
    }
}
