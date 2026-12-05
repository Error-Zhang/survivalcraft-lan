namespace Game {
    public abstract class MountedElectricElementBlock : Block, IElectricElementBlock, IPistonMovable {
        public abstract int GetFace(int value);

        public abstract ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, int value, int x, int y, int z);

        public abstract ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            int value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z);

        public virtual int GetConnectionMask(int value) => int.MaxValue;

        public virtual bool IsMovableByPiston(int value, int pistonFace, int y, out bool isEnd) {
            isEnd = true;
            Block block = BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)];
            return ((MountedElectricElementBlock)block).GetFace(value) == pistonFace;
        }
    }
}