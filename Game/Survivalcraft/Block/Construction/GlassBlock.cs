namespace Game {
    [BlockId("glass")]
    public class GlassBlock : AlphaTestCubeBlock, IFurnitureAppearance {
        public bool IsCollapseSupportBlock_ = false;

        public GeometrySubsetType GetFurnitureSubsetType(int value) => GeometrySubsetType.AlphaTest;

        public override bool ShouldGenerateFace(SubsystemTerrain subsystemTerrain,
            int face,
            int value,
            int neighborValue,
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

        public override bool IsNonAttachable(int value) => false;

        public override bool IsCollapseSupportBlock(SubsystemTerrain subsystemTerrain, int value) => IsCollapseSupportBlock_;
    }
}
