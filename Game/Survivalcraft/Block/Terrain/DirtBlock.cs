namespace Game {
    [BlockId("dirt")]
    public class DirtBlock : CubeBlock {
        public override bool IsSuitableForPlants(int value, int plantValue) => true;
    }
}