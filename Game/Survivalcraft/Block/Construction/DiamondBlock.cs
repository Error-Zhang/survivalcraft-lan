namespace Game {
    [BlockId("diamond")]
    public class DiamondBlock : CubeBlock, IPistonMovable {
        public virtual bool IsMovableByPiston(int value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            return false;
        }
    }
}
