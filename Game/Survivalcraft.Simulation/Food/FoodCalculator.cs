namespace Survivalcraft.Simulation.Food;

public sealed class FoodCalculator {
    private readonly FoodRuleRegistry m_rules;
    private readonly FoodPropertyRegistry m_properties;

    public FoodCalculator(FoodRuleRegistry rules = null, FoodPropertyRegistry properties = null) {
        m_rules = rules ?? new FoodRuleRegistry();
        m_properties = properties ?? new FoodPropertyRegistry();
    }

    public FoodCalculationResult Calculate(FoodCalculationInput input) {
        ArgumentNullException.ThrowIfNull(input);

        Random random = new(input.RandomSeed);
        FoodCalculationContext context = Aggregate(input, random);
        ApplyProcess(context, input.Process);
        context.QualityScore = CalculateQuality(input, context, random);
        m_rules.Apply(context);
        context.Normalize();
        FoodDefaultEffects.Apply(context);
        context.Normalize();

        FoodQuality quality = GetQuality(context.QualityScore);
        FoodNameDescriptor name = FoodNameGenerator.Create(context, quality);
        return new FoodCalculationResult(
            context.Values,
            context.Tags,
            context.TagWeights,
            context.QualityScore,
            quality,
            name,
            context.Effects,
            input.RandomSeed
        );
    }

    private FoodCalculationContext Aggregate(FoodCalculationInput input, Random random) {
        FoodValueSet values = new();
        HashSet<string> tags = new(StringComparer.Ordinal);
        Dictionary<string, float> tagWeights = new(StringComparer.Ordinal);
        float totalAmount = 0f;
        float safety = 0f;
        float spoilRate = 0f;
        float freshness = 0f;
        float contamination = 0f;
        HashSet<string> weightedExtensions = new(StringComparer.Ordinal);
        FoodCookingState cookingState = FoodCookingState.Raw;

        foreach (FoodPortion portion in input.Portions) {
            float amount = portion.Amount;
            FoodValueSet source = portion.Definition.Values;
            totalAmount += amount;
            values.Energy += source.Energy * amount;
            values.Water += source.Water * amount;
            values.Salt += source.Salt * amount;
            values.Satiety += source.Satiety * amount;
            values.Nutrition += source.Nutrition * amount;
            values.Mass += source.Mass * amount;
            values.ConsumeTime += source.ConsumeTime * amount;
            safety += source.Safety * amount;
            spoilRate += source.SpoilRate * amount;
            FoodCondition condition = portion.Condition;
            freshness += condition.Freshness * amount;
            contamination = MathF.Max(contamination, condition.Contamination);
            cookingState = CombineCookingState(cookingState, condition.CookingState);

            foreach (string tag in portion.Definition.Tags) {
                tags.Add(tag);
                tagWeights[tag] = tagWeights.GetValueOrDefault(tag) + amount;
            }
            foreach ((string key, float extension) in source.Extensions) {
                FoodPropertyAggregation aggregation = m_properties.GetAggregation(key);
                switch (aggregation) {
                    case FoodPropertyAggregation.Additive:
                    case FoodPropertyAggregation.WeightedAverage:
                        values.Extensions[key] = values.Extensions.GetValueOrDefault(key) + extension * amount;
                        if (aggregation == FoodPropertyAggregation.WeightedAverage) {
                            weightedExtensions.Add(key);
                        }
                        break;
                    case FoodPropertyAggregation.Maximum:
                        values.Extensions[key] = values.Extensions.TryGetValue(key, out float maximum)
                            ? MathF.Max(maximum, extension)
                            : extension;
                        break;
                    case FoodPropertyAggregation.Minimum:
                        values.Extensions[key] = values.Extensions.TryGetValue(key, out float minimum)
                            ? MathF.Min(minimum, extension)
                            : extension;
                        break;
                }
            }
        }

        values.Nutrition /= totalAmount;
        foreach (string key in weightedExtensions) {
            values.Extensions[key] /= totalAmount;
        }
        values.Safety = safety / totalAmount;
        values.SpoilRate = spoilRate / totalAmount;
        freshness /= totalAmount;
        values.Safety *= freshness;
        values.Safety -= contamination * 0.5f;
        if (cookingState == FoodCookingState.Spoiled) {
            values.Safety *= 0.25f;
            tags.Add("spoiled");
        }
        switch (cookingState) {
            case FoodCookingState.Raw:
                tags.Add("raw");
                break;
            case FoodCookingState.Cooked:
                tags.Add("cooked");
                break;
            case FoodCookingState.Burnt:
                tags.Add("burnt");
                break;
        }

        return new FoodCalculationContext(
            input.Portions,
            input.Process,
            input.Skill,
            random,
            values,
            tags,
            tagWeights,
            totalAmount,
            cookingState,
            0f
        );
    }

    private static void ApplyProcess(FoodCalculationContext context, FoodProcess process) {
        FoodValueSet values = context.Values;
        values.Energy *= SafeMultiplier(process.EnergyMultiplier);
        values.Water *= SafeMultiplier(process.WaterMultiplier);
        values.Salt = MathF.Max(values.Salt, 0f);
        values.Satiety *= SafeMultiplier(process.SatietyMultiplier);
        values.Nutrition *= SafeMultiplier(process.NutritionMultiplier);
        values.Safety = Math.Clamp(values.Safety + process.SafetyDelta, 0f, 1f);
        values.SpoilRate *= SafeMultiplier(process.SpoilRateMultiplier);
        values.ConsumeTime *= SafeMultiplier(process.ConsumeTimeMultiplier);

        foreach (string tag in process.RemoveTags) {
            context.Tags.Remove(tag);
        }
        foreach (string tag in process.AddTags) {
            context.Tags.Add(tag);
            context.TagWeights.TryAdd(tag, context.TotalAmount);
        }
        if (process.ResultCookingState.HasValue) {
            context.CookingState = process.ResultCookingState.Value;
            context.Tags.Remove("raw");
            context.Tags.Remove("cooked");
            context.Tags.Remove("burnt");
            context.Tags.Remove("spoiled");
            context.Tags.Add(process.ResultCookingState.Value.ToString().ToLowerInvariant());
        }
    }

    private static float CalculateQuality(FoodCalculationInput input, FoodCalculationContext context, Random random) {
        float skill = input.Skill;
        float variance = 0.22f * (1f - skill) + 0.03f;
        float randomOffset = (random.NextSingle() * 2f - 1f) * variance;
        float quality = input.Process.QualityBase + input.Process.QualityBonus + 0.35f * skill + randomOffset;
        if (context.CookingState == FoodCookingState.Burnt) {
            quality *= 0.65f;
        }
        if (context.CookingState == FoodCookingState.Spoiled) {
            quality *= 0.25f;
        }
        return quality;
    }

    private static FoodCookingState CombineCookingState(FoodCookingState current, FoodCookingState next) {
        if (current == FoodCookingState.Spoiled || next == FoodCookingState.Spoiled) {
            return FoodCookingState.Spoiled;
        }
        if (current == FoodCookingState.Burnt || next == FoodCookingState.Burnt) {
            return FoodCookingState.Burnt;
        }
        if (current == FoodCookingState.Cooked || next == FoodCookingState.Cooked) {
            return FoodCookingState.Cooked;
        }
        return FoodCookingState.Raw;
    }

    private static float SafeMultiplier(float value) => float.IsFinite(value) && value >= 0f ? value : 1f;

    private static FoodQuality GetQuality(float score) => score switch {
        < 0.25f => FoodQuality.Poor,
        < 0.5f => FoodQuality.Plain,
        < 0.75f => FoodQuality.Good,
        < 0.92f => FoodQuality.Fine,
        _ => FoodQuality.Excellent
    };
}

public static class FoodNameGenerator {
    private static readonly string[] s_categoryTags = ["liquid", "meat", "fish", "fruit", "vegetable", "grain", "mushroom"];
    private static readonly string[] s_flavorTags = ["spicy", "sweet", "sour", "salty", "umami"];

    public static FoodNameDescriptor Create(FoodCalculationContext context, FoodQuality quality) {
        string category = context.Process.ResultCategoryKey;
        if (string.IsNullOrWhiteSpace(category)) {
            category = PickDominantTag(context, s_categoryTags) ?? "dish";
            if (category == "liquid") {
                category = "soup";
            }
        }
        string flavor = PickDominantTag(context, s_flavorTags) ?? "plain";
        return new FoodNameDescriptor(
            quality.ToString().ToLowerInvariant(),
            category,
            context.Process.Id,
            flavor
        );
    }

    private static string PickDominantTag(FoodCalculationContext context, IEnumerable<string> candidates) {
        string result = null;
        float best = 0f;
        foreach (string candidate in candidates) {
            float weight = context.GetTagWeight(candidate);
            if (weight > best) {
                best = weight;
                result = candidate;
            }
        }
        return result;
    }
}
