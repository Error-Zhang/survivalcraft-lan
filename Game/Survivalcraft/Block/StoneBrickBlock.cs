namespace Game {
    [BlockId("stone_brick")]
    public class StoneBrickBlock : PaintedCubeBlock {
        public static int Index = 26;

        public StoneBrickBlock() => CanBeBuiltIntoFurniture = true;
    }
}