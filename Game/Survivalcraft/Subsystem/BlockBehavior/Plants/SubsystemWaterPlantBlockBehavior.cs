namespace Game {
    [SubsystemTemplate("WaterPlantBlockBehavior")]
    public class SubsystemWaterPlantBlockBehavior : SubsystemInWaterBlockBehavior {
        public override void OnNeighborBlockChanged(int x, int y, int z, int neighborX, int neighborY, int neighborZ) {
            base.OnNeighborBlockChanged(x, y, z, neighborX, neighborY, neighborZ);
            int num = Terrain.ExtractContents(SubsystemTerrain.Terrain.GetCellValue(x, y, z));
            int num2 = Terrain.ExtractContents(SubsystemTerrain.Terrain.GetCellValue(x, y - 1, z));
            if (num2 != Registry.BuiltIn.Dirt
                && num2 != Registry.BuiltIn.Sand
                && num2 != Registry.BuiltIn.Clay
                && num2 != num) {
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
