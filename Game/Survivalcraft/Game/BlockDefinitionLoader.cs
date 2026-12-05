namespace Game {
    internal static class BlockDefinitionLoader {
        internal static (string[] Categories, YamlCraftingRecipes.ResolvedRecipe[] Recipes) Prepare(
            IReadOnlyList<BlockRegistration> definitions, Func<string, int> indexOf) {
            if (!definitions.Any(entry => entry.Definition != null)) {
                return ([], []);
            }

            const string extension = ".yml";
            YamlCraftingRecipes craftingRecipes = new();
            YamlBlockDrops drops = new(indexOf);
            YamlEggTypes eggTypes = new();
            string[] categories = YamlBlockDefinition.ReadCategories(
                ContentManager.Get<string>("Blocks/000-Display", extension), "Assets/Blocks/000-Display.yml");
            ContentManager.Dispose("Blocks/000-Display.yml");
            IReadOnlyDictionary<string, Type> subsystemMounts = YamlBlockDefinition.GetSubsystemMountTypes(DatabaseManager.GameDatabase);
            foreach (BlockRegistration entry in definitions.OrderBy(entry => entry.IsBuiltIn ? 0 : 1)
                .ThenBy(entry => entry.PackageName, StringComparer.Ordinal).ThenBy(entry => entry.Definition?.Order ?? 0)) {
                if (entry.Definition is { } definition) {
                    definition.Apply(entry.Block, categories, craftingRecipes, drops, eggTypes, subsystemMounts);
                }
            }
            drops.Apply();
            eggTypes.Apply();
            Block[] blocks = definitions.Select(entry => entry.Block).ToArray();
            return (categories, craftingRecipes.Resolve(indexOf, blocks));
        }
    }
}
