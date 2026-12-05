using System.Collections.Frozen;
using System.Collections.Immutable;
using TemplatesDatabase;

namespace Game {
    public sealed record BlockRegistrySnapshot {
        internal static BlockRegistrySnapshot Empty { get; } = new(
            ImmutableArray.Create(new Block[Terrain.ContentsMask + 1]),
            ImmutableArray.Create(new FluidBlock[Terrain.ContentsMask + 1]),
            FrozenDictionary<string, int>.Empty,
            FrozenDictionary<Type, int>.Empty,
            FrozenDictionary<Type, int>.Empty,
            FrozenDictionary<string, int>.Empty,
            ImmutableArray.Create(new string[Terrain.ContentsMask + 1]),
            [],
            [],
            BuiltInBlocks.Indices.Empty);

        internal BlockRegistrySnapshot(
            ImmutableArray<Block> blocks,
            ImmutableArray<FluidBlock> fluidBlocks,
            FrozenDictionary<string, int> blockNameToIndex,
            FrozenDictionary<Type, int> blockTypeToIndex,
            FrozenDictionary<Type, int> blockTypeToOriginalIndex,
            FrozenDictionary<string, int> blockIndicesById,
            ImmutableArray<string> blockIdsByIndex,
            ImmutableArray<string> categories,
            ImmutableArray<YamlCraftingRecipes.ResolvedRecipe> recipes,
            BuiltInBlocks.Indices builtIn) {
            Blocks = blocks;
            FluidBlocks = fluidBlocks;
            BlockNameToIndex = blockNameToIndex;
            BlockTypeToIndex = blockTypeToIndex;
            BlockTypeToOriginalIndex = blockTypeToOriginalIndex;
            BlockIndicesById = blockIndicesById;
            BlockIdsByIndex = blockIdsByIndex;
            Categories = categories;
            Recipes = recipes;
            BuiltIn = builtIn;
        }

        public ImmutableArray<Block> Blocks { get; }

        public ImmutableArray<FluidBlock> FluidBlocks { get; }

        public ImmutableArray<string> Categories { get; internal init; }

        FrozenDictionary<string, int> BlockNameToIndex { get; }

        FrozenDictionary<Type, int> BlockTypeToIndex { get; }

        internal FrozenDictionary<Type, int> BlockTypeToOriginalIndex { get; }

        FrozenDictionary<string, int> BlockIndicesById { get; }

        internal ImmutableArray<string> BlockIdsByIndex { get; }

        internal ImmutableArray<YamlCraftingRecipes.ResolvedRecipe> Recipes { get; }

        internal BuiltInBlocks.Indices BuiltIn { get; }

        public int GetBlockIndex(string blockName, bool throwIfNotFound = false) {
            bool valueGotten = BlockNameToIndex.TryGetValue(blockName, out int index);
            if (valueGotten) {
                return index;
            }
            if (throwIfNotFound) {
                throw new KeyNotFoundException($"Block with name <{blockName}> is not found.");
            }
            return -1;
        }

        public int GetBlockIndexById(string blockId, bool throwIfNotFound = false) {
            if (BlockIndicesById.TryGetValue(blockId, out int index)) {
                return index;
            }
            if (throwIfNotFound) {
                throw new KeyNotFoundException($"Block with resource ID <{blockId}> is not found.");
            }
            return -1;
        }

        internal ValuesDictionary SaveBlockIds() => SubsystemBlocksManager.WriteBlockIds(BlockIdsByIndex);

        public string GetBlockId(int index) =>
            (uint)index < BlockIdsByIndex.Length ? BlockIdsByIndex[index] : null;

        public int GetBlockIndex<T>(bool throwIfNotFound = false, bool mustBeInSameType = false) where T : Block =>
            GetBlockIndex(typeof(T), throwIfNotFound, mustBeInSameType);

        public int GetBlockIndex(Type blockType, bool throwIfNotFound = false, bool mustBeInSameType = false) {
            int blockIndexByType = BlockTypeToIndex.GetValueOrDefault(blockType, -1);
            if (blockIndexByType >= 0
                && blockIndexByType < Blocks.Length) {
                return blockIndexByType;
            }
            if (mustBeInSameType) {
                if (throwIfNotFound) {
                    throw new KeyNotFoundException($"Block with type <{blockType.AssemblyQualifiedName}> is not found.");
                }
                return -1;
            }
            return GetBlockIndex(blockType.Name, throwIfNotFound);
        }

        public Block GetBlockGeneral<T>(bool throwIfNotFound = false) where T : Block {
            int blockIndex = GetBlockIndex<T>(throwIfNotFound);
            if (blockIndex >= 0
                && blockIndex < Blocks.Length) {
                return Blocks[blockIndex];
            }
            return null;
        }

        public Block GetBlock(string blockName, bool throwIfNotFound = false) {
            int blockIndex = GetBlockIndex(blockName, throwIfNotFound);
            if (blockIndex >= 0
                && blockIndex < Blocks.Length) {
                return Blocks[blockIndex];
            }
            return null;
        }

        public T GetBlock<T>(bool throwIfNotFound = false, bool mustBeInSameType = false) where T : Block {
            int blockIndex = GetBlockIndex<T>(throwIfNotFound, mustBeInSameType);
            if (blockIndex < 0) {
                return null;
            }
            T blockT = Blocks[blockIndex] as T;
            if (blockT == null && throwIfNotFound) {
                throw new InvalidCastException(
                    $"Block <{typeof(T).AssemblyQualifiedName}> is modified into <{Blocks[blockIndex].GetType().AssemblyQualifiedName}> thus not capable for type."
                );
            }
            return blockT; //方块列表中有名为"T"的方块，但无法转化为T也返回null
        }

        public Block GetBlock(Type blockType, bool throwIfNotFound = false, bool mustBeInSameType = false) {
            int blockIndex = GetBlockIndex(blockType, throwIfNotFound, mustBeInSameType);
            if (blockIndex < 0) {
                return null;
            }
            Block block = Blocks[blockIndex];
            if (throwIfNotFound && !blockType.IsInstanceOfType(block)) {
                throw new InvalidCastException(
                    $"Block <{blockType.AssemblyQualifiedName}> is modified into <{block.GetType().AssemblyQualifiedName}> thus not capable for type."
                );
            }
            return block;
        }

        public Block[] FindBlocksByCraftingId(string craftingId) {
            List<Block> blocks = [];
            foreach (Block c in Blocks) {
                if (c != null && c.MatchCrafingId(craftingId)) {
                    blocks.Add(c);
                }
            }
            return blocks.ToArray();
        }
    }
}
