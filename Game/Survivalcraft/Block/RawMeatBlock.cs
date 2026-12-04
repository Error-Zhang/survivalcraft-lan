using Engine;

namespace Game {
    [BlockId("raw_meat")]
    public class RawMeatBlock : FoodBlock {
        public static int Index = 88;

        public RawMeatBlock() : base("Models/Meat", Color.White, 240) { }
    }
}