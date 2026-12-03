using Engine;
namespace Game {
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