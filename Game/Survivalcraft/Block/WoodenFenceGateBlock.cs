using Engine;
namespace Game {
    [BlockId("wooden_fence_gate")]
    public class WoodenFenceGateBlock : FenceGateBlock {
        public static int Index = 166;

        public WoodenFenceGateBlock() : base(
            "Models/WoodenFenceGate",
            0.0625f,
            false,
            false,
            Color.White,
            Color.White
        ) { }
    }
}