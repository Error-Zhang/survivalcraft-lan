using Engine;

namespace Game {
    public class RottenDoughBlock : FoodBlock {
        public static int Index = 247;

        public RottenDoughBlock() : base("Models/Bread", new Color(192, 255, 212), m_compostValue) { }
    }
}