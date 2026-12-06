namespace Game {
    public interface IPistonMovable {
        /// <summary>计算移动规则。isEnd 为 true 时，推动到此为止。</summary>
        bool IsMovableByPiston(long value, int pistonFace, int y, out bool isEnd);
    }
}
