using Engine;

namespace Game {
    [BlockId("raw_fish")]
    public class RawFishBlock : FoodBlock {
        public static int Index = 161;

        public RawFishBlock() : base("Models/Fish", Color.White, 241) { }
    }
}