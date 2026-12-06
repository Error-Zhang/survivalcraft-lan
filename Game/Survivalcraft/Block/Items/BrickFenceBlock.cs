using Engine;
namespace Game {
    [BlockId("brick_fence")]
    public class BrickFenceBlock : FenceBlock {
        public BrickFenceBlock() : base("Models/StoneFence", false, false, new Color(212, 212, 212), Color.White) { }

        public override bool ShouldConnectTo(long value) {
            if (BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)].IsNonAttachable(value)) {
                return base.ShouldConnectTo(value);
            }
            return true;
        }
    }
}