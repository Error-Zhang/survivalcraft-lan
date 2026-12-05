namespace Game {
    [BlockId("bedrock")]
    public class BedrockBlock : CubeBlock, IPistonMovable {
        public virtual bool IsMovableByPiston(int value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            return y > 1;
        }
    }
}