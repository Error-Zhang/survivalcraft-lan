namespace Game {
    [BlockId("sand")]
    public class SandBlock : CubeBlock, IPlantSupport {
        public bool IsSuitableForPlants(int value, int plantValue) {
            int plantContent = Terrain.ExtractContents(plantValue);
            Block plantBlock = BlocksManager.Blocks[plantContent];
            if (plantBlock is SaplingBlock or BasePumpkinBlock) {
                return false;
            }
            return true;
        }
    }
}
