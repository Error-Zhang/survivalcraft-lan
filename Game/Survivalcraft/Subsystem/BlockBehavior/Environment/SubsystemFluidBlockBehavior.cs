using Engine;
using TemplatesDatabase;

namespace Game {
    public abstract partial class SubsystemFluidBlockBehavior : SubsystemBlockBehavior {
        public static Point2[] m_sideNeighbors = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];

        public FluidBlock m_fluidBlock;

        public Dictionary<Point3, bool> m_toUpdate = [];

        public Dictionary<Point3, long> m_toSet = [];

        public Dictionary<Point3, int> m_visited = [];

        public bool m_generateSources;

        public SubsystemTime SubsystemTime { get; set; }

        public SubsystemAudio SubsystemAudio { get; set; }

        public SubsystemAmbientSounds SubsystemAmbientSounds { get; set; }

        public SubsystemFluidBlockBehavior(FluidBlock fluidBlock, bool generateSources) {
            m_fluidBlock = fluidBlock;
            m_generateSources = generateSources;
        }

        public virtual void UpdateIsTop(long value, int x, int y, int z) {
            Terrain terrain = SubsystemTerrain.Terrain;
            if (y < 255) {
                TerrainColumn chunkAtCell = terrain.GetColumnAtCell(x, z);
                if (chunkAtCell != null) {
                    int num = TerrainColumn.CalculateCellIndex(x & 0xF, y, z & 0xF);
                    int contents = Terrain.ExtractContents(chunkAtCell.GetCellValueFast(num + 1));
                    int data = Terrain.ExtractData(value);
                    bool isTop = !m_fluidBlock.IsTheSameFluid(contents);
                    chunkAtCell.SetCellValueFast(num, Terrain.ReplaceData(value, FluidBlock.SetIsTop(data, isTop)));
                }
            }
        }

        public override void OnBlockAdded(long value, long oldValue, int x, int y, int z) {
            UpdateIsTop(value, x, y, z);
        }

        public override void OnBlockModified(long value, long oldValue, int x, int y, int z) {
            UpdateIsTop(value, x, y, z);
        }

        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            m_toUpdate[new Point3 { X = x, Y = y, Z = z }] = true;
            if (neighborY == y + 1) {
                UpdateIsTop(SubsystemTerrain.Terrain.GetCellValueFast(x, y, z), x, y, z);
            }
        }

        public override void OnItemHarvested(int x, int y, int z, long blockValue, ref BlockDropValue dropValue, ref long newBlockValue) {
            newBlockValue = Terrain.MakeBlockValue(m_fluidBlock.BlockIndex);
            dropValue.Value = 0;
            dropValue.Count = 0;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            SubsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            SubsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            SubsystemAmbientSounds = Project.FindSubsystem<SubsystemAmbientSounds>(true);
        }

        public void SpreadFluid() {
            for (int i = 0; i < 2; i++) {
                foreach (Point3 key in m_toUpdate.Keys) {
                    int x = key.X;
                    int y = key.Y;
                    int z = key.Z;
                    long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y, z);
                    int contents = Terrain.ExtractContents(cellValue);
                    int data = Terrain.ExtractData(cellValue);
                    int level = FluidBlock.GetLevel(data);
                    if (m_fluidBlock.IsTheSameFluid(contents)) {
                        long cellValue2 = SubsystemTerrain.Terrain.GetCellValue(x, y - 1, z);
                        int contents2 = Terrain.ExtractContents(cellValue2);
                        int data2 = Terrain.ExtractData(cellValue2);
                        int level2 = FluidBlock.GetLevel(data2);
                        int num = m_fluidBlock.MaxLevel + 1;
                        int num2 = 0;
                        for (int j = 0; j < 4; j++) {
                            long cellValue3 = SubsystemTerrain.Terrain.GetCellValue(x + m_sideNeighbors[j].X, y, z + m_sideNeighbors[j].Y);
                            int contents3 = Terrain.ExtractContents(cellValue3);
                            if (m_fluidBlock.IsTheSameFluid(contents3)) {
                                int level3 = FluidBlock.GetLevel(Terrain.ExtractData(cellValue3));
                                num = MathUtils.Min(num, level3);
                                if (level3 == 0) {
                                    num2++;
                                }
                            }
                        }
                        if (level != 0
                            && level <= num) {
                            int contents4 = Terrain.ExtractContents(SubsystemTerrain.Terrain.GetCellValue(x, y + 1, z));
                            if (!m_fluidBlock.IsTheSameFluid(contents4)) {
                                Set(
                                    x,
                                    y,
                                    z,
                                    num + 1 > m_fluidBlock.MaxLevel ? 0 : Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, num + 1))
                                );
                                continue;
                            }
                        }
                        if (m_generateSources
                            && level != 0
                            && num2 >= 2) {
                            Set(x, y, z, Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, 0)));
                        }
                        else if (m_fluidBlock.IsTheSameFluid(contents2)) {
                            if (level2 > 1) {
                                Set(x, y - 1, z, Terrain.MakeBlockValue(contents2, 0, FluidBlock.SetLevel(data2, 1)));
                            }
                        }
                        else if (!OnFluidInteract(
                                cellValue2,
                                x,
                                y - 1,
                                z,
                                Terrain.MakeBlockValue(m_fluidBlock.BlockIndex, 0, FluidBlock.SetLevel(0, 1))
                            )
                            && level < m_fluidBlock.MaxLevel) {
                            m_visited.Clear();
                            int num3 = LevelAtNearestFall(x + 1, y, z, level + 1, m_visited);
                            int num4 = LevelAtNearestFall(x - 1, y, z, level + 1, m_visited);
                            int num5 = LevelAtNearestFall(x, y, z + 1, level + 1, m_visited);
                            int num6 = LevelAtNearestFall(x, y, z - 1, level + 1, m_visited);
                            int num7 = MathUtils.Min(num3, num4, num5, num6);
                            if (num3 == num7) {
                                FlowTo(x + 1, y, z, level + 1);
                                FlowTo(x, y, z - 1, m_fluidBlock.MaxLevel);
                                FlowTo(x, y, z + 1, m_fluidBlock.MaxLevel);
                            }
                            if (num4 == num7) {
                                FlowTo(x - 1, y, z, level + 1);
                                FlowTo(x, y, z - 1, m_fluidBlock.MaxLevel);
                                FlowTo(x, y, z + 1, m_fluidBlock.MaxLevel);
                            }
                            if (num5 == num7) {
                                FlowTo(x, y, z + 1, level + 1);
                                FlowTo(x - 1, y, z, m_fluidBlock.MaxLevel);
                                FlowTo(x + 1, y, z, m_fluidBlock.MaxLevel);
                            }
                            if (num6 == num7) {
                                FlowTo(x, y, z - 1, level + 1);
                                FlowTo(x - 1, y, z, m_fluidBlock.MaxLevel);
                                FlowTo(x + 1, y, z, m_fluidBlock.MaxLevel);
                            }
                        }
                    }
                }
                m_toUpdate.Clear();
                foreach (KeyValuePair<Point3, long> item in m_toSet) {
                    int x2 = item.Key.X;
                    int y2 = item.Key.Y;
                    int z2 = item.Key.Z;
                    long value = item.Value;
                    int contents5 = Terrain.ExtractContents(item.Value);
                    int cellContents = SubsystemTerrain.Terrain.GetCellContents(x2, y2, z2);
                    FluidBlock fluidBlock = Registry.FluidBlocks[cellContents];
                    if (fluidBlock != null
                        && !fluidBlock.IsTheSameFluid(contents5)) {
                        SubsystemTerrain.DestroyCell(
                            0,
                            x2,
                            y2,
                            z2,
                            value,
                            false,
                            false
                        );
                    }
                    else {
                        SubsystemTerrain.ChangeCell(x2, y2, z2, value);
                    }
                }
                m_toSet.Clear();
                SubsystemTerrain.ProcessModifiedCells();
            }
        }

        public virtual bool OnFluidInteract(long interactValue, int x, int y, int z, long fluidValue) {
            if (!Registry.Blocks[Terrain.ExtractContents(interactValue)].IsFluidBlocker_(interactValue)) {
                SubsystemTerrain.DestroyCell(
                    0,
                    x,
                    y,
                    z,
                    0,
                    false,
                    false
                );
                Set(x, y, z, fluidValue);
                return true;
            }
            return false;
        }

        public void Set(int x, int y, int z, long value) {
            Point3 key = new(x, y, z);
            m_toSet.TryAdd(key, value);
        }

        public void FlowTo(int x, int y, int z, int level) {
            if (level > m_fluidBlock.MaxLevel) {
                return;
            }
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y, z);
            int contents = Terrain.ExtractContents(cellValue);
            int data = Terrain.ExtractData(cellValue);
            if (m_fluidBlock.IsTheSameFluid(contents)) {
                int level2 = FluidBlock.GetLevel(data);
                if (level < level2) {
                    Set(x, y, z, Terrain.MakeBlockValue(contents, 0, FluidBlock.SetLevel(data, level)));
                }
            }
            else {
                OnFluidInteract(cellValue, x, y, z, Terrain.MakeBlockValue(m_fluidBlock.BlockIndex, 0, FluidBlock.SetLevel(0, level)));
            }
        }

        public int LevelAtNearestFall(int x, int y, int z, int level, Dictionary<Point3, int> levels) {
            if (level > m_fluidBlock.MaxLevel) {
                return int.MaxValue;
            }
            if (!levels.TryGetValue(new Point3(x, y, z), out int value)) {
                value = int.MaxValue;
            }
            if (level >= value) {
                return int.MaxValue;
            }
            levels[new Point3(x, y, z)] = level;
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y, z);
            int num = Terrain.ExtractContents(cellValue);
            if (m_fluidBlock.IsTheSameFluid(num)) {
                if (FluidBlock.GetLevel(Terrain.ExtractData(cellValue)) < level) {
                    return int.MaxValue;
                }
            }
            else if (Registry.Blocks[num].IsFluidBlocker_(cellValue)) {
                return int.MaxValue;
            }
            long cellValue2 = SubsystemTerrain.Terrain.GetCellValue(x, y - 1, z);
            int num2 = Terrain.ExtractContents(cellValue2);
            Block block = Registry.Blocks[num2];
            if (m_fluidBlock.IsTheSameFluid(num2)
                || !block.IsFluidBlocker_(cellValue2)) {
                return level;
            }
            int x2 = LevelAtNearestFall(x - 1, y, z, level + 1, levels);
            int x3 = LevelAtNearestFall(x + 1, y, z, level + 1, levels);
            int x4 = LevelAtNearestFall(x, y, z - 1, level + 1, levels);
            int x5 = LevelAtNearestFall(x, y, z + 1, level + 1, levels);
            return MathUtils.Min(x2, x3, x4, x5);
        }
    }
}
