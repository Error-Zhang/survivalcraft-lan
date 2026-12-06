namespace Game {
    [SubsystemTemplate("FenceBlockBehavior")]
    public class SubsystemFenceBlockBehavior : SubsystemBlockBehavior {
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y, z);
            UpdateVariant(cellValue, x, y, z);
        }

        public override void OnBlockAdded(long value, long oldValue, int x, int y, int z) {
            UpdateVariant(value, x, y, z);
        }

        public virtual void UpdateVariant(long value, int x, int y, int z) {
            int num = Terrain.ExtractContents(value);
            if (Registry.Blocks[num] is FenceBlock fenceBlock) {
                long cellValue = SubsystemTerrain.Terrain.GetCellValue(x + 1, y, z);
                long cellValue2 = SubsystemTerrain.Terrain.GetCellValue(x - 1, y, z);
                long cellValue3 = SubsystemTerrain.Terrain.GetCellValue(x, y, z + 1);
                long cellValue4 = SubsystemTerrain.Terrain.GetCellValue(x, y, z - 1);
                int num2 = 0;
                if (fenceBlock.ShouldConnectTo(cellValue)) {
                    num2++;
                }
                if (fenceBlock.ShouldConnectTo(cellValue2)) {
                    num2 += 2;
                }
                if (fenceBlock.ShouldConnectTo(cellValue3)) {
                    num2 += 4;
                }
                if (fenceBlock.ShouldConnectTo(cellValue4)) {
                    num2 += 8;
                }
                int data = Terrain.ExtractData(value);
                long value2 = Terrain.ReplaceData(value, FenceBlock.SetVariant(data, num2));
                SubsystemTerrain.ChangeCell(x, y, z, value2);
            }
        }
    }
}