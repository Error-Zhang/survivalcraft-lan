namespace Survivalcraft.Simulation.Food;

public enum FoodCookingState {
    Raw,
    Cooked,
    Burnt,
    Spoiled
}

public enum FoodQuality {
    Poor,
    Plain,
    Good,
    Fine,
    Excellent
}

public enum FoodPropertyAggregation {
    Additive,
    WeightedAverage,
    Maximum,
    Minimum
}

public sealed class FoodPropertyRegistry {
    private readonly Dictionary<string, FoodPropertyAggregation> m_properties = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, FoodPropertyAggregation> Properties => m_properties;

    public void Register(string id, FoodPropertyAggregation aggregation) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Food property ID cannot be empty.", nameof(id));
        }
        if (!m_properties.TryAdd(id, aggregation)) {
            throw new InvalidOperationException($"Food property '{id}' is already registered.");
        }
    }

    public bool Remove(string id) => m_properties.Remove(id);

    public FoodPropertyAggregation GetAggregation(string id) =>
        m_properties.GetValueOrDefault(id, FoodPropertyAggregation.Additive);
}

public sealed class FoodValueSet {
    public float Energy { get; set; }
    public float Water { get; set; }
    public float Satiety { get; set; }
    public float Nutrition { get; set; }
    public float Safety { get; set; }
    public float SpoilRate { get; set; }
    public float Mass { get; set; }
    public float ConsumeTime { get; set; }

    public Dictionary<string, float> Extensions { get; } = new(StringComparer.Ordinal);

    public FoodValueSet Clone() {
        FoodValueSet result = new() {
            Energy = Energy,
            Water = Water,
            Satiety = Satiety,
            Nutrition = Nutrition,
            Safety = Safety,
            SpoilRate = SpoilRate,
            Mass = Mass,
            ConsumeTime = ConsumeTime
        };
        foreach ((string key, float value) in Extensions) {
            result.Extensions.Add(key, value);
        }
        return result;
    }
}

public sealed class FoodDefinition {
    public FoodDefinition(string id, FoodValueSet values, IEnumerable<string> tags = null) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Food ID cannot be empty.", nameof(id));
        }
        ArgumentNullException.ThrowIfNull(values);

        Id = id;
        Values = values.Clone();
        Tags = new HashSet<string>(tags ?? [], StringComparer.Ordinal);
    }

    public string Id { get; }

    public FoodValueSet Values { get; }

    public HashSet<string> Tags { get; }
}

public readonly record struct FoodCondition(float Freshness, float Contamination, FoodCookingState CookingState) {
    public static FoodCondition Default => new(1f, 0f, FoodCookingState.Raw);

    public FoodCondition Normalize() => new(
        Math.Clamp(float.IsFinite(Freshness) ? Freshness : 0f, 0f, 1f),
        Math.Clamp(float.IsFinite(Contamination) ? Contamination : 0f, 0f, 1f),
        CookingState
    );
}

public readonly record struct FoodPortion {
    public FoodPortion(FoodDefinition definition, float amount)
        : this(definition, amount, FoodCondition.Default) {
    }

    public FoodPortion(FoodDefinition definition, float amount, FoodCondition condition) {
        ArgumentNullException.ThrowIfNull(definition);
        if (!float.IsFinite(amount) || amount <= 0f) {
            throw new ArgumentOutOfRangeException(nameof(amount), "Food amount must be finite and positive.");
        }

        Definition = definition;
        Amount = amount;
        Condition = condition.Normalize();
    }

    public FoodDefinition Definition { get; }

    public float Amount { get; }

    public FoodCondition Condition { get; }
}

public sealed class FoodProcess {
    public FoodProcess(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Food process ID cannot be empty.", nameof(id));
        }
        Id = id;
    }

    public string Id { get; }

    public float EnergyMultiplier { get; init; } = 1f;

    public float WaterMultiplier { get; init; } = 1f;

    public float SatietyMultiplier { get; init; } = 1f;

    public float NutritionMultiplier { get; init; } = 1f;

    public float SafetyDelta { get; init; }

    public float SpoilRateMultiplier { get; init; } = 1f;

    public float ConsumeTimeMultiplier { get; init; } = 1f;

    public float QualityBase { get; init; } = 0.5f;

    public float QualityBonus { get; init; }

    public FoodCookingState? ResultCookingState { get; init; }

    public string ResultCategoryKey { get; init; }

    public HashSet<string> AddTags { get; } = new(StringComparer.Ordinal);

    public HashSet<string> RemoveTags { get; } = new(StringComparer.Ordinal);
}

public sealed class FoodCalculationInput {
    public FoodCalculationInput(IEnumerable<FoodPortion> portions, FoodProcess process, float skill = 0f, int randomSeed = 0) {
        ArgumentNullException.ThrowIfNull(portions);
        ArgumentNullException.ThrowIfNull(process);
        if (!float.IsFinite(skill)) {
            throw new ArgumentOutOfRangeException(nameof(skill));
        }

        Portions = portions.ToArray();
        if (Portions.Count == 0) {
            throw new ArgumentException("At least one food portion is required.", nameof(portions));
        }
        Skill = Math.Clamp(skill, 0f, 1f);
        Process = process;
        RandomSeed = randomSeed;
    }

    public IReadOnlyList<FoodPortion> Portions { get; }

    public FoodProcess Process { get; }

    public float Skill { get; }

    public int RandomSeed { get; }
}

public readonly record struct FoodEffect(string Id, float Magnitude, float Duration);

public readonly record struct FoodNameDescriptor(
    string QualityKey,
    string CategoryKey,
    string ProcessKey,
    string FlavorKey
);

public sealed class FoodCalculationResult {
    internal FoodCalculationResult(
        FoodValueSet values,
        IEnumerable<string> tags,
        IReadOnlyDictionary<string, float> tagWeights,
        float qualityScore,
        FoodQuality quality,
        FoodNameDescriptor name,
        IEnumerable<FoodEffect> effects,
        int randomSeed
    ) {
        Values = values.Clone();
        Tags = new HashSet<string>(tags, StringComparer.Ordinal);
        TagWeights = new Dictionary<string, float>(tagWeights, StringComparer.Ordinal);
        QualityScore = qualityScore;
        Quality = quality;
        Name = name;
        Effects = effects.ToArray();
        RandomSeed = randomSeed;
    }

    public FoodValueSet Values { get; }

    public IReadOnlySet<string> Tags { get; }

    public IReadOnlyDictionary<string, float> TagWeights { get; }

    public float QualityScore { get; }

    public FoodQuality Quality { get; }

    public FoodNameDescriptor Name { get; }

    public IReadOnlyList<FoodEffect> Effects { get; }

    public int RandomSeed { get; }
}
