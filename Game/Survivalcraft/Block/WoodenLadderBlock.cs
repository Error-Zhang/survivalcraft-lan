namespace Game {
    [BlockId("wooden_ladder")]
    public class WoodenLadderBlock : LadderBlock {
        public static int Index = 59;

        public WoodenLadderBlock() : base("Models/WoodenLadder", 0.0625f) { }
    }
}