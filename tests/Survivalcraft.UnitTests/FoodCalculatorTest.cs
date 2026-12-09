using Survivalcraft.Simulation.Food;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class FoodCalculatorTest {
    [Fact]
    public void AggregatesCoreValuesAndTagWeights() {
        FoodDefinition meat = new(
            "meat",
            new FoodValueSet {
                Energy = 0.4f,
                Water = 0.1f,
                Salt = 0.2f,
                Satiety = 0.5f,
                Nutrition = 0.8f,
                Safety = 0.3f,
                SpoilRate = 2f,
                Mass = 1f,
                ConsumeTime = 2f
            },
            ["meat", "protein"]
        );
        FoodDefinition fruit = new(
            "fruit",
            new FoodValueSet {
                Energy = 0.2f,
                Water = 0.6f,
                Salt = 0.05f,
                Satiety = 0.2f,
                Nutrition = 0.6f,
                Safety = 1f,
                SpoilRate = 1f,
                Mass = 1f,
                ConsumeTime = 1f
            },
            ["fruit", "sweet"]
        );
        FoodProcess process = new("raw");

        FoodCalculationResult result = new FoodCalculator().Calculate(
            new FoodCalculationInput([
                new FoodPortion(meat, 2f),
                new FoodPortion(fruit, 1f)
            ], process, randomSeed: 11)
        );

        Assert.Equal(1f, result.Values.Energy, 3);
        Assert.Equal(0.8f, result.Values.Water, 3);
        Assert.Equal(0.45f, result.Values.Salt, 3);
        Assert.Equal(1.2f, result.Values.Satiety, 3);
        Assert.Equal(0.733f, result.Values.Nutrition, 3);
        Assert.Equal(3f, result.Values.Mass, 3);
        Assert.Equal(2f, result.TagWeights["meat"], 3);
        Assert.Contains("fruit", result.Tags);
        Assert.Contains(result.Effects, effect => effect.Id == "hydration");
    }

    [Fact]
    public void ProcessAndSkillModifyQualityDeterministically() {
        FoodDefinition ingredient = new(
            "ingredient",
            new FoodValueSet {
                Energy = 0.2f,
                Water = 0.1f,
                Satiety = 0.2f,
                Nutrition = 0.8f,
                Safety = 0.4f,
                SpoilRate = 1f,
                Mass = 1f,
                ConsumeTime = 1f
            },
            ["meat"]
        );
        FoodProcess cooking = new("cook") {
            SafetyDelta = 0.4f,
            NutritionMultiplier = 0.95f,
            QualityBase = 0.55f,
            ResultCookingState = FoodCookingState.Cooked
        };
        FoodCalculationInput input = new([
            new FoodPortion(ingredient, 1f, new FoodCondition(1f, 0f, FoodCookingState.Raw))
        ], cooking, skill: 0.7f, randomSeed: 23);

        FoodCalculationResult first = new FoodCalculator().Calculate(input);
        FoodCalculationResult second = new FoodCalculator().Calculate(input);

        Assert.Equal(first.QualityScore, second.QualityScore);
        Assert.Equal(first.Name, second.Name);
        Assert.Equal(FoodCookingState.Cooked.ToString().ToLowerInvariant(), first.Tags.Single(tag => tag == "cooked"));
        Assert.True(first.Values.Safety > 0.7f);
    }

    [Fact]
    public void RegisteredRuleCanAddExtensionsAndEffects() {
        FoodRuleRegistry registry = new();
        registry.Register(new AddSpiceRule());
        FoodDefinition ingredient = new(
            "ingredient",
            new FoodValueSet {
                Energy = 0.1f,
                Safety = 1f,
                Mass = 1f
            }
        );

        FoodCalculationResult result = new FoodCalculator(registry).Calculate(
            new FoodCalculationInput([new FoodPortion(ingredient, 1f)], new FoodProcess("raw"), randomSeed: 3)
        );

        Assert.Equal(0.75f, result.Values.Extensions["modid:spice"], 3);
        Assert.Contains(result.Tags, tag => tag == "spicy");
        Assert.Contains(result.Effects, effect => effect.Id == "heat");
    }

    [Fact]
    public void NegativeWaterIsPreservedForSaltyIngredients() {
        FoodDefinition saltedFood = new(
            "salted_food",
            new FoodValueSet {
                Energy = 0.2f,
                Water = -0.15f,
                Safety = 1f,
                Mass = 1f
            },
            ["seasoned"]
        );

        FoodCalculationResult result = new FoodCalculator().Calculate(
            new FoodCalculationInput([new FoodPortion(saltedFood, 1f)], new FoodProcess("raw"))
        );

        Assert.Equal(-0.15f, result.Values.Water, 3);
        Assert.DoesNotContain(result.Effects, effect => effect.Id == "hydration");
    }

    [Fact]
    public void ExtensionPropertiesUseRegisteredAggregation() {
        FoodDefinition first = new(
            "first",
            new FoodValueSet { Mass = 1f, Safety = 1f },
            []
        );
        first.Values.Extensions["modid:potency"] = 0.2f;
        FoodDefinition second = new(
            "second",
            new FoodValueSet { Mass = 1f, Safety = 1f },
            []
        );
        second.Values.Extensions["modid:potency"] = 0.8f;
        FoodPropertyRegistry properties = new();
        properties.Register("modid:potency", FoodPropertyAggregation.WeightedAverage);

        FoodCalculationResult result = new FoodCalculator(properties: properties).Calculate(
            new FoodCalculationInput([
                new FoodPortion(first, 1f),
                new FoodPortion(second, 1f)
            ], new FoodProcess("raw"))
        );

        Assert.Equal(0.5f, result.Values.Extensions["modid:potency"], 3);
    }

    [Fact]
    public void CookingToolsEnforceInputTagsAndExposeProcesses() {
        CookingComponentDefinition pot = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "pot");
        CookingComponentDefinition campfire = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "campfire");
        CookingComponentDefinition stove = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "stove");
        FoodDefinition meat = new("meat", new FoodValueSet { Mass = 1f }, ["meat"]);
        FoodDefinition water = new("water", new FoodValueSet { Mass = 1f }, ["liquid"]);
        FoodDefinition oil = new("oil", new FoodValueSet { Mass = 1f }, ["fat"]);

        CookingAssembly potOnCampfire = new(pot, campfire);
        Assert.False(potOnCampfire.CanAccept([new FoodPortion(meat, 1f)], "stew"));
        Assert.True(potOnCampfire.CanAccept([new FoodPortion(meat, 1f), new FoodPortion(water, 1f)], "stew"));
        Assert.Equal(1.5f, potOnCampfire.GetProcess("stew").ProcessTime, 3);
        Assert.True(new CookingAssembly(stove, pot).Supports("stew"));

        CookingComponentDefinition pan = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "pan");
        CookingAssembly panOnStove = new(pan, stove);
        Assert.True(panOnStove.Supports("fry"));
        Assert.True(panOnStove.CanAccept([new FoodPortion(meat, 1f), new FoodPortion(oil, 1f)], "fry"));

        CookingComponentDefinition oven = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "oven");
        Assert.True(new CookingAssembly(oven).Supports("bake"));
        Assert.Contains("liquid_preferred", pot.Tags);
    }

    [Fact]
    public void CookingSessionCompletesAndPersistsFoodInstance() {
        CookingComponentDefinition pot = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "pot");
        CookingComponentDefinition campfire = CookingComponentDefinitions.CreateDefaults().Single(tool => tool.Id == "campfire");
        CookingAssembly assembly = new(pot, campfire);
        FoodDefinition meat = new(
            "meat",
            new FoodValueSet { Energy = 0.4f, Water = 0f, Nutrition = 0.8f, Safety = 0.5f, Mass = 1f },
            ["meat"]
        );
        FoodDefinition water = new(
            "water",
            new FoodValueSet { Water = 0.8f, Safety = 1f, Mass = 1f },
            ["liquid"]
        );
        CookingSession session = new(
            "dish-1",
            assembly,
            "stew",
            [new FoodPortion(meat, 1f), new FoodPortion(water, 1f)],
            skill: 0.5f,
            randomSeed: 19
        );

        session.Advance(session.RemainingTime);

        Assert.Equal(CookingSessionState.Completed, session.State);
        Assert.NotNull(session.Result);
        Assert.Equal("stew", session.Result.ProcessId);
        Assert.Contains("cooked", session.Result.Tags);
        Assert.Contains("meat", session.Result.SourceIds);

        ValuesDictionary saved = new();
        session.Result.Save(saved);
        FoodInstance loaded = FoodInstance.Load(saved);

        Assert.Equal(session.Result.Id, loaded.Id);
        Assert.Equal(session.Result.ProcessId, loaded.ProcessId);
        Assert.Equal(session.Result.Quality, loaded.Quality);
        Assert.Equal(session.Result.Values.Energy, loaded.Values.Energy, 3);
        Assert.Equal(session.Result.Effects.Count, loaded.Effects.Count);
    }

    private sealed class AddSpiceRule : IFoodCalculationRule {
        public string Id => "modid:add_spice";

        public int Priority => 100;

        public void Apply(FoodCalculationContext context) {
            context.Values.Extensions["modid:spice"] = 0.75f;
            context.Tags.Add("spicy");
            context.TagWeights["spicy"] = context.TotalAmount;
        }
    }
}
