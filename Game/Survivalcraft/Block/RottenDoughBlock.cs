using Engine;

namespace Game {
    [BlockId("rotten_dough")]
    public class RottenDoughBlock : FoodBlock {
        public static int Index = 247;

        public RottenDoughBlock() : base("Models/Bread", new Color(192, 255, 212), m_compostValue) { }
    }
}