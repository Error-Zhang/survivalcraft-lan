using Engine;
using TemplatesDatabase;

namespace Game {
    public abstract partial class SubsystemFluidBlockBehavior : SubsystemBlockBehavior {
        static readonly Point2[] s_sideNeighbors = [new(-1, 0), new(1, 0), new(0, -1), new(0, 1)];

        protected FluidBlock m_fluidBlock;

        readonly Dictionary<Point3, bool> m_toUpdate = [];

        readonly Dictionary<Point3, long> m_toSet = [];

        readonly Dictionary<Point3, int> m_visited = [];

        readonly bool m_generateSources;

        public SubsystemTime SubsystemTime { get; set; }

        public SubsystemAudio SubsystemAudio { get; set; }

        public SubsystemAmbientSounds SubsystemAmbientSounds { get; set; }

        public SubsystemFluidBlockBehavior(FluidBlock fluidBlock, bool generateSources) {
            m_fluidBlock = fluidBlock;
            m_generateSources = generateSources;
        }

        internal void QueueUpdateForTesting(Point3 cell) => m_toUpdate[cell] = true;

        internal bool HasQueuedUpdateForTesting(Point3 cell) => m_toUpdate.ContainsKey(cell);

        internal bool HasQueuedUpdatesForTesting => m_toUpdate.Count > 0;

        internal FluidBlock FluidBlockForTesting {
            get => m_fluidBlock;
            set => m_fluidBlock = value;
        }

        public virtual void UpdateIsTop(long value, int x, int y, int z) {
            if (unchecked((uint)y) >= TerrainColumn.HeightMinusOne || !m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(value))
                || SubsystemTerrain.Terrain.GetColumnAtCell(x, z) is not TerrainColumn column) {
                return;
            }

            lock (column.SectionMutationLock) {
                uint resident = TerrainUpdater.GetCollisionSectionMask(column);
                if ((resident & (1u << (y >> VoxelChunk.SizeBits))) == 0) {
                    return;
                }

                int index = TerrainColumn.CalculateCellIndex(x & TerrainColumn.SizeMinusOne, y, z & TerrainColumn.SizeMinusOne);
                long current = column.GetCellValueFast(index);
                if (!m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(current))) {
                    return;
                }
                if ((resident & (1u << ((y + 1) >> VoxelChunk.SizeBits))) == 0) {
                    Point3 cell = new(x, y, z);
                    WaitForFluidSection(cell, VoxelChunk.GetChunkCoordinates(new Point3(x, y + 1, z)));
                    return;
                }

                bool isTop = !m_fluidBlock.IsTheSameFluid(Terrain.ExtractContents(column.GetCellValueFast(index + 1)));
                int data = Terrain.ExtractData(current);
                int updated = FluidBlock.SetIsTop(data, isTop);
                if (updated != data) {
                    column.SetCellValueFast(index, Terrain.ReplaceData(current, updated));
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
            SubsystemTerrain.SectionReady += OnFluidSectionReady;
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

    }
}
