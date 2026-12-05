namespace Game {
    public readonly record struct BlockFood(FoodType Type, float Nutrition, float SicknessProbability, int RotPeriod) {
        public static BlockFood Get(Block block, int value) =>
            block is IBlockFood food ? food.GetFood(value) : FromSettings(block.Properties.Food);

        public static BlockFood FromSettings(BlockProperties.FoodSettings settings) =>
            new(settings.FoodType, settings.DefaultNutritionalValue, settings.DefaultSicknessProbability, settings.DefaultRotPeriod);
    }

    public interface IBlockFood {
        BlockFood GetFood(int value);
    }

    public interface ICustomBlockConsumption {
        /// <summary>返回 true 表示跳过默认进食流程。</summary>
        bool Eat(ComponentVitalStats vitalStats, int value);
    }
}
