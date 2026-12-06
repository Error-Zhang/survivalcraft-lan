using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class CraftingRecipePublicationTest {
    [Fact]
    public void RecipeChangesTakeEffectWhenPublished() {
        List<CraftingRecipe> original = CraftingRecipesManager.Recipes;
        CraftingRecipe source = new() { ResultValue = 1, ResultCount = 1 };
        source.Ingredients[0] = "test_plank";
        string[] ingredients = new string[9];
        ingredients[0] = "test_plank:0";

        try {
            CraftingRecipesManager.Initialize();
            BlockRegistrySnapshot registry = BlockRegistry.Current;
            CraftingRecipesManager.m_recipes = [source];
            CraftingRecipesManager.PublishRecipes();
            source.ResultCount = 2;

            CraftingRecipe match = CraftingRecipesManager.FindMatchingRecipe(registry, null, ingredients, 0f, 1f);
            Assert.NotNull(match);
            Assert.Equal(1, match.ResultCount);
            match.Ingredients[0] = "test_stick";
            Assert.NotNull(CraftingRecipesManager.FindMatchingRecipe(registry, null, ingredients, 0f, 1f));

            CraftingRecipesManager.PublishRecipes();
            match = CraftingRecipesManager.FindMatchingRecipe(registry, null, ingredients, 0f, 1f);
            Assert.NotNull(match);
            Assert.Equal(2, match.ResultCount);
        }
        finally {
            CraftingRecipesManager.m_recipes = original;
            CraftingRecipesManager.PublishRecipes();
        }
    }

    [Fact]
    public void MatchUsesTheCatalogForTheSuppliedBlockRegistry() {
        List<CraftingRecipe> original = CraftingRecipesManager.Recipes;
        string[] ingredients = new string[9];
        ingredients[0] = "test_plank:0";

        try {
            using BlockRegistryFixture first = BlockRegistryFixture.Install((1, new CubeBlock()));
            BlockRegistrySnapshot firstRegistry = BlockRegistry.Current;
            PublishRecipe(resultValue: 1);

            using BlockRegistryFixture second = BlockRegistryFixture.Install((2, new CubeBlock()));
            BlockRegistrySnapshot secondRegistry = BlockRegistry.Current;
            PublishRecipe(resultValue: 2);

            Assert.Equal(1, CraftingRecipesManager.FindMatchingRecipe(firstRegistry, null, ingredients, 0f, 1f).ResultValue);
            Assert.Equal(2, CraftingRecipesManager.FindMatchingRecipe(secondRegistry, null, ingredients, 0f, 1f).ResultValue);
        }
        finally {
            CraftingRecipesManager.Initialize();
            CraftingRecipesManager.m_recipes = original;
            CraftingRecipesManager.PublishRecipes();
        }
    }

    static void PublishRecipe(int resultValue) {
        CraftingRecipesManager.Initialize();
        CraftingRecipe recipe = new() { ResultValue = resultValue, ResultCount = 1 };
        recipe.Ingredients[0] = "test_plank";
        CraftingRecipesManager.Recipes.Add(recipe);
        CraftingRecipesManager.PublishRecipes();
    }
}
