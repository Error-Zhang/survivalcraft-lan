using Engine;
namespace Game {
    [BlockId("stone_fence")]
    public class StoneFenceBlock : FenceBlock {
        public StoneFenceBlock() : base("Models/StoneFence", false, false, new Color(212, 212, 212), Color.White) { }

        public override bool ShouldConnectTo(long value) {
            if (BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)].IsNonAttachable(value)) {
                return base.ShouldConnectTo(value);
            }
            return true;
        }
    }
}