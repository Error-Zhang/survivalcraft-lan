namespace Game {
    [SubsystemTemplate("GravestoneBlockBehavior")]
    public class SubsystemGravestoneBlockBehavior : SubsystemBlockBehavior {
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            long cellValue = SubsystemTerrain.Terrain.GetCellValue(x, y - 1, z);
            if (Registry.Blocks[Terrain.ExtractContents(cellValue)].IsNonAttachable(cellValue)) {
                SubsystemTerrain.DestroyCell(
                    0,
                    x,
                    y,
                    z,
                    0,
                    false,
                    false
                );
            }
        }
    }
}