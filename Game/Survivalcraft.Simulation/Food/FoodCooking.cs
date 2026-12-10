using TemplatesDatabase;

namespace Survivalcraft.Simulation.Food;

public enum CookingSessionState {
    Cooking,
    Completed,
    Cancelled
}

public sealed class FoodInstance {
    private FoodInstance(
        string id,
        string processId,
        FoodCalculationResult result,
        IEnumerable<string> sourceIds,
        float freshness,
        float contamination
    ) {
        Id = id;
        ProcessId = processId;
        Values = result.Values.Clone();
        Tags = new HashSet<string>(result.Tags, StringComparer.Ordinal);
        QualityScore = result.QualityScore;
        Quality = result.Quality;
        Name = result.Name;
        Effects = result.Effects.ToArray();
        RandomSeed = result.RandomSeed;
        SourceIds = sourceIds.ToArray();
        Freshness = Math.Clamp(freshness, 0f, 1f);
        Contamination = Math.Clamp(contamination, 0f, 1f);
    }

    public string Id { get; }

    public string ProcessId { get; }

    public FoodValueSet Values { get; }

    public IReadOnlySet<string> Tags { get; }

    public float QualityScore { get; }

    public FoodQuality Quality { get; }

    public FoodNameDescriptor Name { get; }

    public IReadOnlyList<FoodEffect> Effects { get; }

    public int RandomSeed { get; }

    public IReadOnlyList<string> SourceIds { get; }

    public float Freshness { get; private set; }

    public float Contamination { get; private set; }

    public static FoodInstance FromResult(
        string id,
        string processId,
        FoodCalculationResult result,
        IEnumerable<string> sourceIds,
        float freshness = 1f,
        float contamination = 0f
    ) {
        if (string.IsNullOrWhiteSpace(id)) {
            throw new ArgumentException("Food instance ID cannot be empty.", nameof(id));
        }
        if (string.IsNullOrWhiteSpace(processId)) {
            throw new ArgumentException("Food process ID cannot be empty.", nameof(processId));
        }
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(sourceIds);
        return new FoodInstance(id, processId, result, sourceIds, freshness, contamination);
    }

    public FoodDefinition ToDefinition() {
        FoodValueSet values = Values.Clone();
        values.Safety *= Freshness;
        values.Safety -= Contamination * 0.5f;
        return new FoodDefinition(Id, values, Tags);
    }

    public FoodPortion ToPortion(float amount = 1f) =>
        new(ToDefinition(), amount, new FoodCondition(Freshness, Contamination, GetCookingState()));

    public void AdvanceFreshness(float amount) {
        if (!float.IsFinite(amount) || amount < 0f) {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }
        Freshness = Math.Clamp(Freshness - Values.SpoilRate * amount, 0f, 1f);
    }

    public void Save(ValuesDictionary valuesDictionary) {
        ArgumentNullException.ThrowIfNull(valuesDictionary);
        valuesDictionary.SetValue("Id", Id);
        valuesDictionary.SetValue("ProcessId", ProcessId);
        valuesDictionary.SetValue("RandomSeed", RandomSeed);
        valuesDictionary.SetValue("Freshness", Freshness);
        valuesDictionary.SetValue("Contamination", Contamination);
        valuesDictionary.SetValue("QualityScore", QualityScore);
        valuesDictionary.SetValue("Quality", Quality.ToString());
        valuesDictionary.SetValue("NameQuality", Name.QualityKey);
        valuesDictionary.SetValue("NameCategory", Name.CategoryKey);
        valuesDictionary.SetValue("NameProcess", Name.ProcessKey);
        valuesDictionary.SetValue("NameFlavor", Name.FlavorKey);
        valuesDictionary.SetValue("Tags", string.Join(',', Tags.Order(StringComparer.Ordinal)));
        valuesDictionary.SetValue("SourceIds", string.Join(',', SourceIds));
        valuesDictionary.SetValue("Energy", Values.Energy);
        valuesDictionary.SetValue("Water", Values.Water);
        valuesDictionary.SetValue("Salt", Values.Salt);
        valuesDictionary.SetValue("Satiety", Values.Satiety);
        valuesDictionary.SetValue("Nutrition", Values.Nutrition);
        valuesDictionary.SetValue("Safety", Values.Safety);
        valuesDictionary.SetValue("SpoilRate", Values.SpoilRate);
        valuesDictionary.SetValue("Mass", Values.Mass);
        valuesDictionary.SetValue("ConsumeTime", Values.ConsumeTime);

        ValuesDictionary extensions = new();
        foreach ((string key, float value) in Values.Extensions) {
            extensions.SetValue(key, value);
        }
        valuesDictionary.SetValue("Extensions", extensions);

        ValuesDictionary effects = new();
        for (int i = 0; i < Effects.Count; i++) {
            ValuesDictionary effect = new();
            effect.SetValue("Id", Effects[i].Id);
            effect.SetValue("Magnitude", Effects[i].Magnitude);
            effect.SetValue("Duration", Effects[i].Duration);
            effects.SetValue(i.ToString(), effect);
        }
        valuesDictionary.SetValue("Effects", effects);
    }

    public static FoodInstance Load(ValuesDictionary valuesDictionary) {
        ArgumentNullException.ThrowIfNull(valuesDictionary);
        FoodValueSet values = new() {
            Energy = valuesDictionary.GetValue<float>("Energy"),
            Water = valuesDictionary.GetValue<float>("Water"),
            Salt = valuesDictionary.GetValue("Salt", 0f),
            Satiety = valuesDictionary.GetValue<float>("Satiety"),
            Nutrition = valuesDictionary.GetValue<float>("Nutrition"),
            Safety = valuesDictionary.GetValue<float>("Safety"),
            SpoilRate = valuesDictionary.GetValue<float>("SpoilRate"),
            Mass = valuesDictionary.GetValue<float>("Mass"),
            ConsumeTime = valuesDictionary.GetValue<float>("ConsumeTime")
        };
        foreach (KeyValuePair<string, object> extension in valuesDictionary.GetValue<ValuesDictionary>("Extensions")) {
            values.Extensions[extension.Key] = (float)extension.Value;
        }

        HashSet<string> tags = Split(valuesDictionary.GetValue<string>("Tags"));
        string[] sourceIds = Split(valuesDictionary.GetValue<string>("SourceIds")).ToArray();
        FoodQuality quality = Enum.Parse<FoodQuality>(valuesDictionary.GetValue<string>("Quality"));
        FoodNameDescriptor name = new(
            valuesDictionary.GetValue<string>("NameQuality"),
            valuesDictionary.GetValue<string>("NameCategory"),
            valuesDictionary.GetValue<string>("NameProcess"),
            valuesDictionary.GetValue<string>("NameFlavor")
        );
        List<FoodEffect> effects = [];
        foreach (KeyValuePair<string, object> item in valuesDictionary.GetValue<ValuesDictionary>("Effects")) {
            ValuesDictionary effect = (ValuesDictionary)item.Value;
            effects.Add(new FoodEffect(
                effect.GetValue<string>("Id"),
                effect.GetValue<float>("Magnitude"),
                effect.GetValue<float>("Duration")
            ));
        }

        FoodCalculationResult result = FoodCalculationResult.CreateForStorage(
            values,
            tags,
            valuesDictionary.GetValue<float>("QualityScore"),
            quality,
            name,
            effects,
            valuesDictionary.GetValue<int>("RandomSeed")
        );
        return FromResult(
            valuesDictionary.GetValue<string>("Id"),
            valuesDictionary.GetValue<string>("ProcessId"),
            result,
            sourceIds,
            valuesDictionary.GetValue<float>("Freshness"),
            valuesDictionary.GetValue<float>("Contamination")
        );
    }

    private FoodCookingState GetCookingState() => Tags.Contains("burnt")
        ? FoodCookingState.Burnt
        : Tags.Contains("cooked") || Tags.Contains("smoked") || Tags.Contains("fermented") || Tags.Contains("pickled")
            ? FoodCookingState.Cooked
            : FoodCookingState.Raw;

    private static HashSet<string> Split(string value) => value
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToHashSet(StringComparer.Ordinal);
}

public sealed class CookingSession {
    private readonly FoodCalculator m_calculator;
    private readonly FoodCalculationInput m_input;
    private readonly string m_instanceId;
    private float m_remainingTime;

    public CookingSession(
        string instanceId,
        CookingAssembly assembly,
        string processId,
        IEnumerable<FoodPortion> portions,
        float skill = 0f,
        int randomSeed = 0,
        FoodCalculator calculator = null
    ) {
        if (string.IsNullOrWhiteSpace(instanceId)) {
            throw new ArgumentException("Food instance ID cannot be empty.", nameof(instanceId));
        }
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(portions);
        FoodPortion[] portionArray = portions.ToArray();
        if (!assembly.CanAccept(portionArray, processId)) {
            throw new InvalidOperationException($"Cooking assembly cannot accept process '{processId}'.");
        }

        FoodProcess process = assembly.GetProcess(processId);
        if (!float.IsFinite(process.ProcessTime) || process.ProcessTime <= 0f) {
            throw new InvalidOperationException($"Food process '{processId}' has invalid process time.");
        }
        m_instanceId = instanceId;
        m_input = new FoodCalculationInput(portionArray, process, skill, randomSeed);
        m_calculator = calculator ?? new FoodCalculator();
        m_remainingTime = process.ProcessTime;
        State = CookingSessionState.Cooking;
    }

    public CookingSessionState State { get; private set; }

    public float RemainingTime => m_remainingTime;

    public float ProcessTime => m_input.Process.ProcessTime;

    public FoodInstance Result { get; private set; }

    public void Advance(float elapsedSeconds) {
        if (!float.IsFinite(elapsedSeconds) || elapsedSeconds < 0f) {
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        }
        if (State != CookingSessionState.Cooking) {
            return;
        }
        m_remainingTime = MathF.Max(m_remainingTime - elapsedSeconds, 0f);
        if (m_remainingTime <= 0f) {
            Complete();
        }
    }

    public void Complete() {
        if (State != CookingSessionState.Cooking) {
            return;
        }
        FoodCalculationResult calculation = m_calculator.Calculate(m_input);
        Result = FoodInstance.FromResult(
            m_instanceId,
            m_input.Process.Id,
            calculation,
            m_input.Portions.Select(portion => portion.Definition.Id),
            freshness: 1f,
            contamination: m_input.Portions.Max(portion => portion.Condition.Contamination)
        );
        m_remainingTime = 0f;
        State = CookingSessionState.Completed;
    }

    public void Cancel() {
        if (State == CookingSessionState.Cooking) {
            State = CookingSessionState.Cancelled;
            m_remainingTime = 0f;
        }
    }
}
