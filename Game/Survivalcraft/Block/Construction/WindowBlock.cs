namespace Game {
    [BlockId("window")]
    public class WindowBlock : AlphaTestCubeBlock {
        public bool IsCollapseSupportBlock_ = false;
        public override bool IsNonAttachable(long value) => false;

        public override bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, long value) => IsCollapseSupportBlock_;
    }
}