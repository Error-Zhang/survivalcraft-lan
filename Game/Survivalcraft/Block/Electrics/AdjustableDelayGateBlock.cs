namespace Game {
    [BlockId("adjustable_delay_gate")]
    public class AdjustableDelayGateBlock : RotateableMountedElectricElementBlock {
        public AdjustableDelayGateBlock() : base("Models/Gates", "AdjustableDelayGate", 0.375f) { }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            showDebris = true;
            if (toolLevel >= Properties.Mining.RequiredToolLevel) {
                int delay = GetDelay(Terrain.ExtractData(oldValue));
                int data = SetDelay(0, delay);
                showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, data, BlockIndex);
            }
        }

        public override ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z) =>
            new AdjustableDelayGateElectricElement(subsystemElectricity, new CellFace(x, y, z, GetFace(value)));

        public override ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z) {
            int data = Terrain.ExtractData(value);
            if (GetFace(value) == face) {
                ElectricConnectorDirection? connectorDirection = SubsystemElectricity.GetConnectorDirection(
                    GetFace(value),
                    GetRotation(data),
                    connectorFace
                );
                if (connectorDirection == ElectricConnectorDirection.Bottom) {
                    return ElectricConnectorType.Input;
                }
                if (connectorDirection == ElectricConnectorDirection.Top
                    || connectorDirection == ElectricConnectorDirection.In) {
                    return ElectricConnectorType.Output;
                }
            }
            return null;
        }

        public static int GetDelay(int data) => (data >> 5) & 0xFF;

        public static int SetDelay(int data, int delay) => (data & -8161) | ((delay & 0xFF) << 5);
    }
}