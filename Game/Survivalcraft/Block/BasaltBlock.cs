namespace Game {
    [BlockId("basalt")]
    public class BasaltBlock : PaintedCubeBlock {
        public static int Index = 67;

        public BasaltBlock() => CanBeBuiltIntoFurniture = true;
    }
}