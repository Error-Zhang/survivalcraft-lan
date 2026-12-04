namespace Game {
    [BlockId("iron")]
    public class IronBlock : CubeBlock {
        public static int Index = 46;

        public IronBlock() => CanBeBuiltIntoFurniture = true;
    }
}