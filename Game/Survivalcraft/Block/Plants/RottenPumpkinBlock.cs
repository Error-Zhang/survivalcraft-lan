namespace Game {
    [BlockId("rotten_pumpkin")]
    public class RottenPumpkinBlock : BasePumpkinBlock {
        public RottenPumpkinBlock() : base(true) { }

        public override bool IsMovableByPiston(int value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            return false;
        }
    }
}