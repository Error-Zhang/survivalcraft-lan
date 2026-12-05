namespace Game {
    public interface IProceduralCraftingRecipeProvider {
        IEnumerable<CraftingRecipe> GetProceduralCraftingRecipes();
    }

    public interface IAdHocCraftingRecipeProvider {
        CraftingRecipe GetAdHocCraftingRecipe(SubsystemTerrain terrain, string[] ingredients, float heatLevel, float playerLevel);
    }
}
