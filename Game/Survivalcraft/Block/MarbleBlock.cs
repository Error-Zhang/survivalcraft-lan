namespace Game {
    [BlockId("marble")]
    public class MarbleBlock : PaintedCubeBlock {
        public static int Index = 68;

        public MarbleBlock() => CanBeBuiltIntoFurniture = true;
    }
}