using Engine;
namespace Game {
    [BlockId("iron_fence")]
    public class IronFenceBlock : FenceBlock {
        public static int Index = 193;

        public IronFenceBlock() : base("Models/IronFence", true, true, new Color(192, 192, 192), new Color(80, 80, 80)) { }
    }
}