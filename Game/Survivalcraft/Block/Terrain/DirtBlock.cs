namespace Game {
    [BlockId("dirt")]
    public class DirtBlock : CubeBlock, IPlantSupport {
        public bool IsSuitableForPlants(long value, long plantValue) => true;
    }
}