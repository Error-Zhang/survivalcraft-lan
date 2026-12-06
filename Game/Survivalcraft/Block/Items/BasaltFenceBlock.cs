using Engine;
namespace Game {
    [BlockId("basalt_fence")]
    public class BasaltFenceBlock : FenceBlock {
        public BasaltFenceBlock() : base("Models/StoneFence", false, false, new Color(212, 212, 212), Color.White) { }

        public override bool ShouldConnectTo(long value) {
            if (BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)].IsNonAttachable(value)) {
                return base.ShouldConnectTo(value);
            }
            return true;
        }
    }
}