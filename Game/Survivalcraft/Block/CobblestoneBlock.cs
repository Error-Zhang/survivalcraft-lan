namespace Game {
    [BlockId("cobblestone")]
    public class CobblestoneBlock : PaintedCubeBlock {
        public static int Index = 5;

        public CobblestoneBlock() => CanBeBuiltIntoFurniture = true;
    }
}