namespace Game {
    internal sealed class BlockRegistrySnapshot(
        Block[] blocks,
        FluidBlock[] fluidBlocks,
        Dictionary<string, int> blockNameToIndex,
        Dictionary<Type, int> blockTypeToIndex,
        Dictionary<Type, int> blockTypeToOriginalIndex,
        Dictionary<string, int> blockIndicesById,
        string[] blockIdsByIndex,
        List<string> categories,
        YamlCraftingRecipes.ResolvedRecipe[] recipes) {
        internal static BlockRegistrySnapshot Empty { get; } = new(
            new Block[Terrain.ContentsMask + 1],
            new FluidBlock[Terrain.ContentsMask + 1],
            new Dictionary<string, int>(StringComparer.Ordinal),
            new Dictionary<Type, int>(),
            new Dictionary<Type, int>(),
            new Dictionary<string, int>(StringComparer.Ordinal),
            new string[Terrain.ContentsMask + 1],
            [],
            []);

        public Block[] Blocks { get; } = blocks;

        public FluidBlock[] FluidBlocks { get; } = fluidBlocks;

        public Dictionary<string, int> BlockNameToIndex { get; } = blockNameToIndex;

        public Dictionary<Type, int> BlockTypeToIndex { get; } = blockTypeToIndex;

        public Dictionary<Type, int> BlockTypeToOriginalIndex { get; } = blockTypeToOriginalIndex;

        public Dictionary<string, int> BlockIndicesById { get; } = blockIndicesById;

        public string[] BlockIdsByIndex { get; } = blockIdsByIndex;

        public List<string> Categories { get; } = categories;

        public YamlCraftingRecipes.ResolvedRecipe[] Recipes { get; } = recipes;
    }
}
