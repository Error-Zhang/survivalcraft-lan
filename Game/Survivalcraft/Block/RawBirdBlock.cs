using Engine;

namespace Game {
    [BlockId("raw_bird")]
    public class RawBirdBlock : FoodBlock {
        public static int Index = 77;

        public RawBirdBlock() : base("Models/Bird", new Color(224, 170, 164), 239) { }
    }
}