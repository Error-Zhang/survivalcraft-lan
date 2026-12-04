using Engine;
namespace Game {
    [BlockId("basalt_fence")]
    public class BasaltFenceBlock : FenceBlock {
        public static int Index = 163;

        public BasaltFenceBlock() : base("Models/StoneFence", false, false, new Color(212, 212, 212), Color.White) { }

        public override bool ShouldConnectTo(int value) {
            if (BlocksManager.Blocks[Terrain.ExtractContents(value)].IsNonAttachable(value)) {
                return base.ShouldConnectTo(value);
            }
            return true;
        }
    }
}