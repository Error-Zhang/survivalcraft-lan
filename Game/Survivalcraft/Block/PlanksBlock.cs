namespace Game {
    [BlockId("planks")]
    public class PlanksBlock : PaintedCubeBlock {
        public static int Index = 21;

        public PlanksBlock() => CanBeBuiltIntoFurniture = true;
    }
}