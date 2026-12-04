using Engine;

namespace Game {
    [BlockId("bread")]
    public class BreadBlock : FoodBlock {
        public static int Index = 177;

        public BreadBlock() : base("Models/Bread", Color.White, 242) { }
    }
}