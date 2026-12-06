namespace Game {
    public interface IElectricElementBlock {
        ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z);

        ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z);

        int GetConnectionMask(long value);
    }
}