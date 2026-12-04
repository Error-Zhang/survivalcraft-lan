using Engine;

namespace Game {
    [BlockId("cooked_meat")]
    public class CookedMeatBlock : FoodBlock {
        public static int Index = 89;

        public CookedMeatBlock() : base("Models/Meat", new Color(155, 122, 51), 240) { }
    }
}