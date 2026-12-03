using Engine;

namespace Game {
    public class RottenFishBlock : FoodBlock {
        public static int Index = 241;

        public RottenFishBlock() : base("Models/Fish", Color.White, m_compostValue) { }
    }
}