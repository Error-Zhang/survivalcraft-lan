using Engine;

namespace Game {
    [BlockId("cooked_fish")]
    public class CookedFishBlock : FoodBlock {
        public static int Index = 162;

        public CookedFishBlock() : base("Models/Fish", new Color(160, 80, 40), 241) { }
    }
}