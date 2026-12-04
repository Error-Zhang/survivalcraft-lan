namespace Game {
    [BlockId("granite")]
    public class GraniteBlock : PaintedCubeBlock {
        public static int Index = 3;

        public GraniteBlock() => CanBeBuiltIntoFurniture = true;
    }
}