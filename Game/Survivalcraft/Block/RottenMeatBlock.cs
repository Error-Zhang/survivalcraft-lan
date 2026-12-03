using Engine;

namespace Game {
    public class RottenMeatBlock : FoodBlock {
        public static int Index = 240;

        public RottenMeatBlock() : base("Models/Meat", Color.White, m_compostValue) { }
    }
}