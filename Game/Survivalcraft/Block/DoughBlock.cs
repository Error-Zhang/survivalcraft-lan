using Engine;

namespace Game {
    [BlockId("dough")]
    public class DoughBlock : FoodBlock {
        public static int Index = 176;

        public DoughBlock() : base("Models/Bread", new Color(241, 231, 214), 247) { }
    }
}