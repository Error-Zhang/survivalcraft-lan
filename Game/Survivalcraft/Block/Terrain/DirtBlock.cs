namespace Game {
    [BlockId("dirt")]
    public class DirtBlock : CubeBlock, IPlantSupport {
        public bool IsSuitableForPlants(int value, int plantValue) => true;
    }
}