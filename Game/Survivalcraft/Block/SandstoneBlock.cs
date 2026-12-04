namespace Game {
    [BlockId("sandstone")]
    public class SandstoneBlock : PaintedCubeBlock {
        public static int Index = 4;

        public SandstoneBlock() => CanBeBuiltIntoFurniture = true;
    }
}