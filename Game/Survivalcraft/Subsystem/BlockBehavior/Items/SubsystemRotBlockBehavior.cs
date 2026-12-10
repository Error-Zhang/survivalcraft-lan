using Engine;
using Survivalcraft.Simulation.Food;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("RotBlockBehavior")]
    public class SubsystemRotBlockBehavior : SubsystemPollableBlockBehavior {
        public const int MaxRot = 1;

        public SubsystemItemsScanner m_subsystemItemsScanner;

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemFoodInstances m_subsystemFoodInstances;

        public double m_lastRotTime;

        public int m_rotStep;

        public const float m_rotPeriod = 60f;

        public bool m_isRotEnabled;

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemItemsScanner = Project.FindSubsystem<SubsystemItemsScanner>(true);
            m_subsystemFoodInstances = Project.FindSubsystem<SubsystemFoodInstances>(true);
            m_lastRotTime = valuesDictionary.GetValue<double>("LastRotTime");
            m_rotStep = valuesDictionary.GetValue<int>("RotStep");
            m_subsystemItemsScanner.ItemsScanned += ItemsScanned;
            m_isRotEnabled = m_subsystemGameInfo.WorldSettings.Rules.GameMode != 0 && m_subsystemGameInfo.WorldSettings.Rules.GameMode != GameMode.Adventure;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            base.Save(valuesDictionary);
            valuesDictionary.SetValue("LastRotTime", m_lastRotTime);
            valuesDictionary.SetValue("RotStep", m_rotStep);
        }

        public override void OnPoll(long value, int x, int y, int z, int pollPass) {
            if (m_isRotEnabled) {
                int num = Terrain.ExtractContents(value);
                Block block = Registry.Blocks[num];
                int rotPeriod = GetRotPeriod(block, value);
                if (rotPeriod > 0
                    && pollPass % rotPeriod == 0) {
                    int num2 = block.GetDamage(value) + 1;
                    value = num2 > 1 ? block.GetDamageDestructionValue(value) : block.SetDamage(value, num2);
                    SubsystemTerrain.ChangeCell(x, y, z, value);
                }
            }
        }

        public void ItemsScanned(ReadOnlyList<ScannedItemData> items) {
            int num = (int)((m_subsystemGameInfo.TotalElapsedGameTime - m_lastRotTime) / 60.0);
            if (num > 0) {
                if (m_isRotEnabled) {
                    var blocks = Registry.Blocks;
                    foreach (ScannedItemData item in items) {
                        int num2 = Terrain.ExtractContents(item.Value);
                        Block block = blocks[num2];
                        int rotPeriod = GetRotPeriod(block, item.Value);
                        if (rotPeriod > 0) {
                            int num3 = block.GetDamage(item.Value);
                            for (int i = 0; i < num; i++) {
                                if (num3 > 1) {
                                    break;
                                }
                                if ((i + m_rotStep) % rotPeriod == 0) {
                                    num3++;
                                }
                            }
                            if (num3 <= 1) {
                                m_subsystemItemsScanner.TryModifyItem(item, block.SetDamage(item.Value, num3));
                            }
                            else {
                                if (string.Equals(block.ResourceId, "cooked_food", StringComparison.Ordinal)) {
                                    m_subsystemFoodInstances.Remove(item.Value);
                                }
                                m_subsystemItemsScanner.TryModifyItem(item, block.GetDamageDestructionValue(item.Value));
                            }
                        }
                    }
                }
                m_rotStep += num;
                m_lastRotTime += num * 60f;
            }
        }
        private static int GetRotPeriod(Block block, long value) {
            float spoilRate = FoodDefinitionProvider.Get(block, value).Values.SpoilRate;
            return spoilRate > 0f ? Math.Max(1, (int)MathF.Round(1f / spoilRate)) : 0;
        }
    }
}
