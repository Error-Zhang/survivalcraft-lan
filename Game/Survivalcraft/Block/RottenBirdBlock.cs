using Engine;

namespace Game {
    [BlockId("rotten_bird")]
    public class RottenBirdBlock : FoodBlock {
        public static int Index = 239;

        public RottenBirdBlock() : base("Models/Bird", Color.White, m_compostValue) { }
    }
}