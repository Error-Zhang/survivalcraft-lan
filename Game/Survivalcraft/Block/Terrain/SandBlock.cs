namespace Game {
    [BlockId("sand")]
    public class SandBlock : CubeBlock, IPlantSupport {
        public bool IsSuitableForPlants(long value, long plantValue) {
            int plantContent = Terrain.ExtractContents(plantValue);
            Block plantBlock = BlockRegistry.Current.Blocks[plantContent];
            if (plantBlock is SaplingBlock or BasePumpkinBlock) {
                return false;
            }
            return true;
        }
    }
}
