namespace Game {
    [BlockId("framed_glass")]
    public class FramedGlassBlock : AlphaTestCubeBlock {
        public bool IsCollapseSupportBlock_ = false;

        public override bool ShouldGenerateFace(SubsystemTerrain subsystemTerrain,
            int face,
            long value,
            long neighborValue,
            int x,
            int y,
            int z) {
            if (Terrain.ExtractContents(neighborValue) == BlockIndex) {
                return false;
            }
            return base.ShouldGenerateFace(
                subsystemTerrain,
                face,
                value,
                neighborValue,
                x,
                y,
                z
            );
        }

        public override bool IsNonAttachable(long value) => false;

        public override bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, long value) => IsCollapseSupportBlock_;
    }
}