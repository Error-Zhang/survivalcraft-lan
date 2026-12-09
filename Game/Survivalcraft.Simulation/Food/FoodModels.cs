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
    public float Salt { get; set; }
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
            Salt = Salt,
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

    public float ProcessTime { get; init; } = 1f;

    public float QualityBase { get; init; } = 0.5f;

    public float QualityBonus { get; init; }

    public FoodCookingState? ResultCookingState { get; init; }

    public string ResultCategoryKey { get; init; }

    public HashSet<string> AddTags { get; } = new(StringComparer.Ordinal);

    public HashSet<string> RemoveTags { get; } = new(StringComparer.Ordinal);

    public static FoodProcess Combine(FoodProcess first, FoodProcess second) {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (!string.Equals(first.Id, second.Id, StringComparison.Ordinal)) {
            throw new ArgumentException("Food processes must have the same ID to be combined.");
        }

        FoodProcess result = new(first.Id) {
            EnergyMultiplier = first.EnergyMultiplier * second.EnergyMultiplier,
            WaterMultiplier = first.WaterMultiplier * second.WaterMultiplier,
            SatietyMultiplier = first.SatietyMultiplier * second.SatietyMultiplier,
            NutritionMultiplier = first.NutritionMultiplier * second.NutritionMultiplier,
            SafetyDelta = first.SafetyDelta + second.SafetyDelta,
            SpoilRateMultiplier = first.SpoilRateMultiplier * second.SpoilRateMultiplier,
            ConsumeTimeMultiplier = first.ConsumeTimeMultiplier * second.ConsumeTimeMultiplier,
            ProcessTime = MathF.Max(first.ProcessTime, second.ProcessTime),
            QualityBase = Math.Clamp((first.QualityBase + second.QualityBase) * 0.5f, 0f, 1f),
            QualityBonus = first.QualityBonus + second.QualityBonus,
            ResultCookingState = second.ResultCookingState ?? first.ResultCookingState,
            ResultCategoryKey = second.ResultCategoryKey ?? first.ResultCategoryKey
        };
        result.AddTags.UnionWith(first.AddTags);
        result.AddTags.UnionWith(second.AddTags);
        result.RemoveTags.UnionWith(first.RemoveTags);
        result.RemoveTags.UnionWith(second.RemoveTags);
        return result;
    }
}

public enum CookingComponentKind {
    HeatSource,
    Container,
    Integrated
}

public sealed class CookingComponentDefinition {
    private readonly Dictionary<string, FoodProcess> m_processes;

    public CookingComponentDefinition(
        string id,
        CookingComponentKind kind,
        int inputSlots,
        float maxMass,
        IEnumerable<FoodProcess> processes,
        IEnumerable<string> tags = null,
        IEnumerable<string> requiredInputTags = null,
        IReadOnlyDictionary<string, float> properties = null
    ) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Cooking component ID cannot be empty.", nameof(id));
        }
        if (inputSlots <= 0) {
            throw new ArgumentOutOfRangeException(nameof(inputSlots));
        }
        if (!float.IsFinite(maxMass) || maxMass <= 0f) {
            throw new ArgumentOutOfRangeException(nameof(maxMass));
        }
        ArgumentNullException.ThrowIfNull(processes);

        Id = id;
        Kind = kind;
        InputSlots = inputSlots;
        MaxMass = maxMass;
        m_processes = processes.ToDictionary(process => process.Id, StringComparer.Ordinal);
        Tags = new HashSet<string>(tags ?? [], StringComparer.Ordinal);
        RequiredInputTags = new HashSet<string>(requiredInputTags ?? [], StringComparer.Ordinal);
        Properties = properties == null
            ? new Dictionary<string, float>(StringComparer.Ordinal)
            : new Dictionary<string, float>(properties, StringComparer.Ordinal);
    }

    public string Id { get; }

    public CookingComponentKind Kind { get; }

    public int InputSlots { get; }

    public float MaxMass { get; }

    public IReadOnlyDictionary<string, FoodProcess> Processes => m_processes;

    public HashSet<string> Tags { get; }

    public HashSet<string> RequiredInputTags { get; }

    public IReadOnlyDictionary<string, float> Properties { get; }

    public bool Supports(string processId) => m_processes.ContainsKey(processId);

    public bool CanAccept(IReadOnlyList<FoodPortion> portions, string processId) {
        if (!Supports(processId) || portions == null || portions.Count == 0 || portions.Count > InputSlots) {
            return false;
        }
        if (RequiredInputTags.Any(requiredTag => portions.All(portion => !portion.Definition.Tags.Contains(requiredTag)))) {
            return false;
        }
        float mass = portions.Sum(portion => portion.Amount * portion.Definition.Values.Mass);
        return float.IsFinite(mass) && mass <= MaxMass;
    }

    public FoodProcess GetProcess(string processId) => m_processes.TryGetValue(processId, out FoodProcess process)
        ? process
        : throw new InvalidOperationException($"Cooking component '{Id}' does not support process '{processId}'.");
}

public sealed class CookingAssembly {
    public CookingAssembly(CookingComponentDefinition first, CookingComponentDefinition second = null) {
        ArgumentNullException.ThrowIfNull(first);
        if (second != null && second == first) {
            throw new ArgumentException("Cooking components must be distinct.", nameof(second));
        }
        First = first;
        Second = second;
    }

    public CookingComponentDefinition First { get; }

    public CookingComponentDefinition Second { get; }

    public int InputSlots => Second?.Kind == CookingComponentKind.Container ? Second.InputSlots : First.InputSlots;

    public float MaxMass => Second?.Kind == CookingComponentKind.Container ? Second.MaxMass : First.MaxMass;

    public bool Supports(string processId) => First.Supports(processId) && (Second == null || Second.Supports(processId));

    public bool CanAccept(IReadOnlyList<FoodPortion> portions, string processId) {
        if (!Supports(processId) || portions == null || portions.Count == 0 || portions.Count > InputSlots) {
            return false;
        }
        IEnumerable<string> requiredTags = First.RequiredInputTags.Concat(Second?.RequiredInputTags ?? []);
        if (requiredTags.Any(requiredTag => portions.All(portion => !portion.Definition.Tags.Contains(requiredTag)))) {
            return false;
        }
        float mass = portions.Sum(portion => portion.Amount * portion.Definition.Values.Mass);
        return float.IsFinite(mass) && mass <= MaxMass;
    }

    public FoodProcess GetProcess(string processId) {
        if (!Supports(processId)) {
            throw new InvalidOperationException($"Cooking assembly does not support process '{processId}'.");
        }
        return Second == null
            ? First.GetProcess(processId)
            : FoodProcess.Combine(First.GetProcess(processId), Second.GetProcess(processId));
    }
}

public static class CookingComponentDefinitions {
    public static IReadOnlyList<CookingComponentDefinition> CreateDefaults() => [
        new CookingComponentDefinition(
            "campfire",
            CookingComponentKind.HeatSource,
            inputSlots: 2,
            maxMass: 4f,
            processes: [
                CreateProcess("cook", 1f, 0.25f, 0.95f, 0.7f, 1.15f, 0.45f, 0.18f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("stew", 1.35f, 0.3f, 1.2f, 1f, 1.05f, 0.45f, 0.22f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("boil", 1.15f, 0.25f, 1.1f, 0.95f, 1f, 0.45f, 0.18f, FoodCookingState.Cooked, "cooked")
            ],
            tags: ["fuel_required", "unstable_heat"]
        ),
        new CookingComponentDefinition(
            "stove",
            CookingComponentKind.HeatSource,
            inputSlots: 2,
            maxMass: 6f,
            processes: [
                CreateProcess("cook", 1f, 0.25f, 0.95f, 0.9f, 1f, 0.58f, 0.08f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("stew", 1.2f, 0.3f, 1.15f, 0.95f, 1f, 0.62f, 0.08f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("boil", 1f, 0.3f, 1.1f, 0.9f, 1f, 0.6f, 0.08f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("fry", 1f, 0.15f, 0.75f, 0.9f, 1.05f, 0.62f, 0.08f, FoodCookingState.Cooked, "cooked")
            ],
            tags: ["fuel_required", "stable_heat"]
        ),
        new CookingComponentDefinition(
            "pot",
            CookingComponentKind.Container,
            inputSlots: 6,
            maxMass: 12f,
            processes: [
                CreateProcess("stew", 1.5f, 0.35f, 1.15f, 1f, 1f, 0.55f, 0.12f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("boil", 1.15f, 0.3f, 1.1f, 0.9f, 0.95f, 0.5f, 0.1f, FoodCookingState.Cooked, "cooked")
            ],
            tags: ["liquid_preferred"],
            requiredInputTags: ["liquid"]
        ),
        new CookingComponentDefinition(
            "kettle",
            CookingComponentKind.Container,
            inputSlots: 2,
            maxMass: 5f,
            processes: [
                CreateProcess("boil", 1.1f, 0.2f, 1.05f, 0.9f, 1f, 0.5f, 0.06f, FoodCookingState.Cooked, "cooked")
            ],
            requiredInputTags: ["liquid"],
            tags: ["liquid_required"]
        ),
        new CookingComponentDefinition(
            "pan",
            CookingComponentKind.Container,
            inputSlots: 3,
            maxMass: 6f,
            processes: [
                CreateProcess("fry", 1.1f, 0.1f, 0.7f, 0.9f, 1.05f, 0.55f, 0.1f, FoodCookingState.Cooked, "cooked")
            ],
            tags: ["oil_preferred"]
        ),
        new CookingComponentDefinition(
            "oven",
            CookingComponentKind.Integrated,
            inputSlots: 4,
            maxMass: 8f,
            processes: [
                CreateProcess("bake", 1.8f, 0.3f, 0.7f, 0.95f, 1.05f, 0.65f, 0.04f, FoodCookingState.Cooked, "cooked"),
                CreateProcess("cook", 1.4f, 0.25f, 0.75f, 0.9f, 1.05f, 0.6f, 0.05f, FoodCookingState.Cooked, "cooked")
            ],
            tags: ["fuel_required", "stable_heat"]
        ),
        new CookingComponentDefinition(
            "smoker",
            CookingComponentKind.Integrated,
            inputSlots: 4,
            maxMass: 8f,
            processes: [
                CreateProcess("smoke", 2.5f, 0.15f, 0.65f, 0.9f, 0.95f, 0.55f, 0.08f, FoodCookingState.Cooked, "smoked")
            ],
            tags: ["fuel_required", "slow"]
        ),
        new CookingComponentDefinition(
            "drying_rack",
            CookingComponentKind.Integrated,
            inputSlots: 4,
            maxMass: 6f,
            processes: [
                CreateProcess("dry", 3f, 0f, 0.25f, 0.95f, 0.9f, 0.5f, 0.03f, FoodCookingState.Raw, "dried")
            ],
            tags: ["slow", "no_fuel"]
        ),
        new CookingComponentDefinition(
            "fermentation_barrel",
            CookingComponentKind.Integrated,
            inputSlots: 4,
            maxMass: 10f,
            processes: [
                CreateProcess("ferment", 4f, 0.05f, 1f, 1f, 0.95f, 0.5f, 0.02f, FoodCookingState.Cooked, "fermented"),
                CreateProcess("pickle", 3f, 0.1f, 1f, 1f, 0.95f, 0.5f, 0.02f, FoodCookingState.Cooked, "pickled")
            ],
            tags: ["slow", "liquid_preferred"],
            requiredInputTags: ["liquid"]
        )
    ];

    private static FoodProcess CreateProcess(
        string id,
        float processTime,
        float safetyDelta,
        float waterMultiplier,
        float nutritionMultiplier,
        float spoilRateMultiplier,
        float qualityBase,
        float qualityBonus,
        FoodCookingState cookingState,
        string resultTag
    ) {
        FoodProcess process = new(id) {
            ProcessTime = processTime,
            WaterMultiplier = waterMultiplier,
            NutritionMultiplier = nutritionMultiplier,
            SafetyDelta = safetyDelta,
            SpoilRateMultiplier = spoilRateMultiplier,
            QualityBase = qualityBase,
            QualityBonus = qualityBonus,
            ResultCookingState = cookingState
        };
        process.AddTags.Add(resultTag);
        return process;
    }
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

    internal static FoodCalculationResult CreateForStorage(
        FoodValueSet values,
        IEnumerable<string> tags,
        float qualityScore,
        FoodQuality quality,
        FoodNameDescriptor name,
        IEnumerable<FoodEffect> effects,
        int randomSeed
    ) => new(values, tags, new Dictionary<string, float>(StringComparer.Ordinal), qualityScore, quality, name, effects, randomSeed);

    public FoodValueSet Values { get; }

    public IReadOnlySet<string> Tags { get; }

    public IReadOnlyDictionary<string, float> TagWeights { get; }

    public float QualityScore { get; }

    public FoodQuality Quality { get; }

    public FoodNameDescriptor Name { get; }

    public IReadOnlyList<FoodEffect> Effects { get; }

    public int RandomSeed { get; }
}
