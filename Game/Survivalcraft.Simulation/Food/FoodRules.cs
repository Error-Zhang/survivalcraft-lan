namespace Survivalcraft.Simulation.Food;

public interface IFoodCalculationRule {
    string Id { get; }

    int Priority { get; }

    void Apply(FoodCalculationContext context);
}

public sealed class FoodRuleRegistry {
    private readonly Dictionary<string, IFoodCalculationRule> m_rules = new(StringComparer.Ordinal);

    public IReadOnlyCollection<IFoodCalculationRule> Rules => m_rules.Values;

    public void Register(IFoodCalculationRule rule) {
        ArgumentNullException.ThrowIfNull(rule);
        if (string.IsNullOrWhiteSpace(rule.Id)) {
            throw new ArgumentException("Food rule ID cannot be empty.", nameof(rule));
        }
        if (!m_rules.TryAdd(rule.Id, rule)) {
            throw new InvalidOperationException($"Food rule '{rule.Id}' is already registered.");
        }
    }

    public bool Remove(string id) => m_rules.Remove(id);

    internal void Apply(FoodCalculationContext context) {
        foreach (IFoodCalculationRule rule in m_rules.Values.OrderBy(rule => rule.Priority).ThenBy(rule => rule.Id, StringComparer.Ordinal)) {
            rule.Apply(context);
        }
    }
}

public sealed class FoodCalculationContext {
    internal FoodCalculationContext(
        IReadOnlyList<FoodPortion> portions,
        FoodProcess process,
        float skill,
        Random random,
        FoodValueSet values,
        HashSet<string> tags,
        Dictionary<string, float> tagWeights,
        float totalAmount,
        FoodCookingState cookingState,
        float qualityScore
    ) {
        Portions = portions;
        Process = process;
        Skill = skill;
        Random = random;
        Values = values;
        Tags = tags;
        TagWeights = tagWeights;
        TotalAmount = totalAmount;
        CookingState = cookingState;
        QualityScore = qualityScore;
    }

    public IReadOnlyList<FoodPortion> Portions { get; }

    public FoodProcess Process { get; }

    public float Skill { get; }

    public Random Random { get; }

    public FoodValueSet Values { get; }

    public HashSet<string> Tags { get; }

    public Dictionary<string, float> TagWeights { get; }

    public List<FoodEffect> Effects { get; } = [];

    public float TotalAmount { get; }

    public FoodCookingState CookingState { get; set; }

    public float QualityScore { get; set; }

    public void AddEffect(string id, float magnitude, float duration = 0f) {
        if (string.IsNullOrWhiteSpace(id) || !float.IsFinite(magnitude) || !float.IsFinite(duration)) {
            return;
        }
        Effects.Add(new FoodEffect(id, magnitude, MathF.Max(duration, 0f)));
    }

    public float GetTagWeight(string tag) => TagWeights.TryGetValue(tag, out float weight) ? weight : 0f;

    public float GetTagRatio(string tag) => TotalAmount > 0f ? Math.Clamp(GetTagWeight(tag) / TotalAmount, 0f, 1f) : 0f;

    internal void Normalize() {
        Values.Energy = float.IsFinite(Values.Energy) ? MathF.Max(Values.Energy, 0f) : 0f;
        Values.Water = float.IsFinite(Values.Water) ? Values.Water : 0f;
        Values.Salt = float.IsFinite(Values.Salt) ? MathF.Max(Values.Salt, 0f) : 0f;
        Values.Satiety = float.IsFinite(Values.Satiety) ? MathF.Max(Values.Satiety, 0f) : 0f;
        Values.Nutrition = float.IsFinite(Values.Nutrition) ? MathF.Max(Values.Nutrition, 0f) : 0f;
        Values.Safety = float.IsFinite(Values.Safety) ? Math.Clamp(Values.Safety, 0f, 1f) : 0f;
        Values.SpoilRate = float.IsFinite(Values.SpoilRate) ? MathF.Max(Values.SpoilRate, 0f) : 0f;
        Values.Mass = float.IsFinite(Values.Mass) ? MathF.Max(Values.Mass, 0f) : 0f;
        Values.ConsumeTime = float.IsFinite(Values.ConsumeTime) ? MathF.Max(Values.ConsumeTime, 0f) : 0f;
        QualityScore = Math.Clamp(QualityScore, 0f, 1f);
    }
}

internal static class FoodDefaultEffects {
    public static void Apply(FoodCalculationContext context) {
        int effectCount = 0;
        if (context.Values.Energy > 0.01f && effectCount < 4) {
            context.AddEffect("energy", context.Values.Energy);
            effectCount++;
        }
        if (context.Values.Water > 0.01f && effectCount < 4) {
            context.AddEffect("hydration", context.Values.Water);
            effectCount++;
        }
        if (context.Values.Salt > 0.01f && effectCount < 4) {
            context.AddEffect("salt", context.Values.Salt);
            effectCount++;
        }
        if (context.Values.Satiety > 0.01f && effectCount < 4) {
            context.AddEffect("satiety", context.Values.Satiety);
            effectCount++;
        }
        if (context.Values.Nutrition > 0.5f && effectCount < 4) {
            context.AddEffect("nutrition", context.Values.Nutrition);
            effectCount++;
        }
        if (context.Values.Safety < 0.35f && effectCount < 4) {
            context.AddEffect("food_poisoning_risk", 1f - context.Values.Safety);
            effectCount++;
        }
        if (context.Tags.Contains("spicy") && effectCount < 4) {
            context.AddEffect("heat", MathF.Max(context.GetTagRatio("spicy"), 0.1f));
            effectCount++;
        }
        if (context.Tags.Contains("caffeine") && effectCount < 4) {
            context.AddEffect("wakefulness", MathF.Max(context.GetTagRatio("caffeine"), 0.1f));
            effectCount++;
        }
        if (context.Tags.Contains("alcohol") && effectCount < 4) {
            context.AddEffect("intoxication", MathF.Max(context.GetTagRatio("alcohol"), 0.1f), 180f);
        }
        if (context.Tags.Contains("comfort") && effectCount < 4) {
            context.AddEffect("comfort", MathF.Max(context.GetTagRatio("comfort"), 0.1f), 90f);
        }
        if (context.Tags.Contains("stimulant") && effectCount < 4) {
            context.AddEffect("stimulant", MathF.Max(context.GetTagRatio("stimulant"), 0.1f), 60f);
        }
        if (context.Tags.Contains("painkiller") && effectCount < 4) {
            context.AddEffect("painkiller", MathF.Max(context.GetTagRatio("painkiller"), 0.1f));
        }
        if (context.Tags.Contains("bandage") && effectCount < 4) {
            context.AddEffect("bandage", MathF.Max(context.GetTagRatio("bandage"), 0.1f));
        }
        if (context.Tags.Contains("antiseptic") && effectCount < 4) {
            context.AddEffect("antiseptic", MathF.Max(context.GetTagRatio("antiseptic"), 0.1f));
        }
        if (context.Tags.Contains("adrenaline") && effectCount < 4) {
            context.AddEffect("adrenaline", MathF.Max(context.GetTagRatio("adrenaline"), 0.1f), 45f);
        }
    }
}
