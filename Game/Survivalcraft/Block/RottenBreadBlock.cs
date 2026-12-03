using Engine;

namespace Game {
    public class RottenBreadBlock : FoodBlock {
        public static int Index = 242;

        public RottenBreadBlock() : base("Models/Bread", Color.White, m_compostValue) { }
    }
}