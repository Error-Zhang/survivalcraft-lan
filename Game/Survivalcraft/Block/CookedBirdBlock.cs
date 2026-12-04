using Engine;

namespace Game {
    [BlockId("cooked_bird")]
    public class CookedBirdBlock : FoodBlock {
        public static int Index = 78;

        public CookedBirdBlock() : base("Models/Bird", new Color(150, 69, 15), 239) { }
    }
}