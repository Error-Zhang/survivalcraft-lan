namespace Game {
    [BlockId("clay")]
    public class ClayBlock : PaintedCubeBlock {
        public static int Index = 72;

        public ClayBlock() => CanBeBuiltIntoFurniture = true;
    }
}