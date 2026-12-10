using Survivalcraft.Simulation.Food;

namespace Game;

public interface IFoodDefinitionProvider {
    FoodDefinition GetFoodDefinition(long value);
}

public interface ICustomFoodConsumption {
    bool Consume(ComponentVitalStats vitalStats, long value);
}

public static class FoodDefinitionProvider {
    public static FoodDefinition Get(Block block, long value) {
        if (string.Equals(block.ResourceId, "cooked_food", StringComparison.Ordinal)
            && GameManager.Project?.FindSubsystem<SubsystemFoodInstances>() is { } foodInstances
            && foodInstances.TryGet(value, out FoodInstance instance)) {
            return instance.ToDefinition();
        }
        return block is IFoodDefinitionProvider provider
            ? provider.GetFoodDefinition(value)
            : FromSettings(block.ResourceId ?? $"block:{block.BlockIndex}", block.Properties.Food);
    }

    public static FoodDefinition FromSettings(string id, BlockProperties.FoodSettings settings) {
        id = string.IsNullOrWhiteSpace(id) ? "food" : id;
        HashSet<string> tags = settings.Tags
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        return new FoodDefinition(
            id,
            new FoodValueSet {
                Energy = MathF.Max(settings.Energy, 0f),
                Water = settings.Water,
                Salt = MathF.Max(settings.Salt, 0f),
                Satiety = MathF.Max(settings.Satiety, 0f),
                Nutrition = MathF.Max(settings.Nutrition, 0f),
                Safety = Math.Clamp(settings.Safety, 0f, 1f),
                SpoilRate = MathF.Max(settings.SpoilRate, 0f),
                Mass = MathF.Max(settings.Mass, 0f),
                ConsumeTime = MathF.Max(settings.ConsumeTime, 0f)
            },
            tags
        );
    }
}
