namespace Game {
    [BlockId("match")]
    public class MatchBlock : FlatBlock {
        public override int GetPriorityUse(int value, ComponentMiner componentMiner) => 1;
    }
}