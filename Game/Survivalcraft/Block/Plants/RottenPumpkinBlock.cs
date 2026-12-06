namespace Game {
    [BlockId("rotten_pumpkin")]
    public class RottenPumpkinBlock : BasePumpkinBlock, IPistonMovable {
        public RottenPumpkinBlock() : base(true) { }

        public virtual bool IsMovableByPiston(long value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            return false;
        }
    }
}