using System.Collections.Frozen;
using Engine.Voxels;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class CraftingRecipePublicationTest {
    [Fact]
    public void LootResultSupportsNamespacedBlockIdsAndFullState() {
        const string resourceId = "example.mod:sample_block";
        const int index = VoxelValue.MaximumBlockId;
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot snapshot = new(
            empty.Blocks,
            empty.FluidBlocks,
            new Dictionary<string, int> { [nameof(CubeBlock)] = index }.ToFrozenDictionary(),
            FrozenDictionary<Type, int>.Empty,
            empty.BlockTypeToOriginalIndex,
            new Dictionary<string, int> { [resourceId] = index }.ToFrozenDictionary(),
            empty.BlockIdsByIndex,
            empty.Categories,
            empty.Recipes,
            empty.BuiltIn
        );
        using BlockRegistryFixture registry = BlockRegistryFixture.Install(snapshot);

        Assert.Equal(Terrain.MakeBlockValue(index), CraftingRecipesManager.DecodeResult(resourceId));
        long expected = Terrain.MakeBlockValue(index, 0, VoxelValue.MaximumData);
        Assert.Equal(expected, CraftingRecipesManager.DecodeResult($"{resourceId}:{VoxelValue.MaximumData}"));
        Assert.Equal(expected, CraftingRecipesManager.DecodeResult($"{nameof(CubeBlock)}:{VoxelValue.MaximumData}"));
        Assert.Throws<InvalidDataException>(() => CraftingRecipesManager.DecodeResult($"{resourceId}:{VoxelValue.MaximumData + 1}"));
        Assert.Throws<InvalidDataException>(() => CraftingRecipesManager.DecodeResult($"{resourceId}:-1"));
    }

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

    [Fact]
    public void FurnacePreservesProgressWhenAddingTheSameIngredient() {
        List<CraftingRecipe> original = CraftingRecipesManager.Recipes;
        CraftingRecipe recipe = new() { ResultValue = 2, ResultCount = 1, RequiredHeatLevel = 1f };
        recipe.Ingredients[0] = "test_ore";
        ComponentFurnace furnace = new() {
            m_entity = new Entity { m_components = [] },
            m_subsystemTerrain = new SubsystemTerrain(),
            m_slots = [new(), new(), new(), new()],
            m_furnaceSize = 1,
            m_heatLevel = 1f
        };

        try {
            using BlockRegistryFixture registry = BlockRegistryFixture.Install((1, new SmeltingTestBlock()), (2, new SmeltingTestBlock()));
            CraftingRecipesManager.Initialize();
            CraftingRecipesManager.Recipes.Add(recipe);
            CraftingRecipesManager.PublishRecipes();
            furnace.AddSlotItems(0, 1, 1);
            furnace.UpdateSmeltingRecipe();
            Assert.NotNull(furnace.m_smeltingRecipe);
            furnace.m_smeltingProgress = 0.5f;

            furnace.AddSlotItems(0, 1, 1);
            furnace.UpdateSmeltingRecipe();

            Assert.Equal(0.5f, furnace.SmeltingProgress);

            recipe.ResultCount = 2;
            CraftingRecipesManager.PublishRecipes();
            furnace.UpdateSmeltingRecipe();

            Assert.Equal(2, furnace.m_smeltingRecipe.ResultCount);
            Assert.Equal(0f, furnace.SmeltingProgress);

            recipe.ResultCount = 11;
            CraftingRecipesManager.PublishRecipes();
            furnace.UpdateSmeltingRecipe();

            Assert.Null(furnace.m_smeltingRecipe);
            Assert.Equal(2, furnace.GetSlotCount(0));
        }
        finally {
            CraftingRecipesManager.Initialize();
            CraftingRecipesManager.m_recipes = original;
            CraftingRecipesManager.PublishRecipes();
        }
    }

    sealed class SmeltingTestBlock : CubeBlock {
        public override string GetCraftingId(long value) => "test_ore";

        public override int GetMaxStacking(long value) => 10;
    }

    static void PublishRecipe(int resultValue) {
        CraftingRecipesManager.Initialize();
        CraftingRecipe recipe = new() { ResultValue = resultValue, ResultCount = 1 };
        recipe.Ingredients[0] = "test_plank";
        CraftingRecipesManager.Recipes.Add(recipe);
        CraftingRecipesManager.PublishRecipes();
    }
}
