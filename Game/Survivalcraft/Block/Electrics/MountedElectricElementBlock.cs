namespace Game {
    public abstract class MountedElectricElementBlock : Block, IElectricElementBlock, IPistonMovable {
        public abstract int GetFace(long value);

        public abstract ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z);

        public abstract ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z);

        public virtual int GetConnectionMask(long value) => int.MaxValue;

        public virtual bool IsMovableByPiston(long value, int pistonFace, int y, out bool isEnd) {
            isEnd = true;
            Block block = BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)];
            return ((MountedElectricElementBlock)block).GetFace(value) == pistonFace;
        }
    }
}