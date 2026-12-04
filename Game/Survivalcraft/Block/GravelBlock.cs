namespace Game {
    [BlockId("gravel")]
    public class GravelBlock : CubeBlock {
        public static int Index = 6;

        public GravelBlock() => IsCollapsable = true;
    }
}