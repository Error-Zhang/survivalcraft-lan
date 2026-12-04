namespace Game {
    [BlockId("bricks")]
    public class BricksBlock : PaintedCubeBlock {
        public static int Index = 73;

        public BricksBlock() => CanBeBuiltIntoFurniture = true;
    }
}