namespace Game {
    [BlockId("iron_ladder")]
    public class IronLadderBlock : LadderBlock {
        public static int Index = 213;

        public IronLadderBlock() : base("Models/IronLadder", 3f / 32f) { }
    }
}