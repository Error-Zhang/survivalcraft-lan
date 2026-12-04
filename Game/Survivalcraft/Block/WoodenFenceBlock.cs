using Engine;
namespace Game {
    [BlockId("wooden_fence")]
    public class WoodenFenceBlock : FenceBlock {
        public static int Index = 94;

        public WoodenFenceBlock() : base("Models/WoodenFence", false, false, Color.White, Color.White) { }
    }
}