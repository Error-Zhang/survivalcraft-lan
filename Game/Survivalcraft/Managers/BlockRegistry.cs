using System.Reflection;
using Engine;
using TemplatesDatabase;

namespace Game {
    public static class BlockRegistry {
        static BlockRegistrySnapshot m_current = BlockRegistrySnapshot.Empty;

        public static Block[] Blocks => m_current.Blocks;

        public static FluidBlock[] FluidBlocks => m_current.FluidBlocks;

        public static IReadOnlyDictionary<string, int> BlockNameToIndex => m_current.BlockNameToIndex;

        public static IReadOnlyDictionary<Type, int> BlockTypeToIndex => m_current.BlockTypeToIndex;

        public static IReadOnlyDictionary<Type, int> BlockTypeToOriginalIndex => m_current.BlockTypeToOriginalIndex;

        internal static IReadOnlyList<YamlCraftingRecipes.ResolvedRecipe> BlockRecipes => m_current.Recipes;

        internal static event Action RegistryChanged;

        public static List<string> Categories => m_current.Categories;

        public static void Initialize() {
            InitializeBlocks(null);
            PostProcessBlocksLoad();
        }

        public static void InitializeCategories() => Categories.Clear();

        public static int GetBlockIndex(string BlockName, bool throwIfNotFound = false) {
            bool valueGotten = BlockNameToIndex.TryGetValue(BlockName, out int index);
            if (valueGotten) {
                return index;
            }
            if (throwIfNotFound) {
                throw new KeyNotFoundException($"Block with name <{BlockName}> is not found.");
            }
            return -1;
        }

        public static int GetBlockIndexById(string blockId, bool throwIfNotFound = false) {
            if (m_current.BlockIndicesById.TryGetValue(blockId, out int index)) {
                return index;
            }
            if (throwIfNotFound) {
                throw new KeyNotFoundException($"Block with resource ID <{blockId}> is not found.");
            }
            return -1;
        }

        internal static ValuesDictionary SaveCurrentBlockIds() => SubsystemBlocksManager.WriteBlockIds(m_current.BlockIdsByIndex);

        public static string GetBlockId(int index) =>
            (uint)index < m_current.BlockIdsByIndex.Length ? m_current.BlockIdsByIndex[index] : null;

        public static int GetBlockIndex<T>(bool throwIfNotFound = false, bool mustBeInSameType = false) where T : Block =>
            GetBlockIndex(typeof(T), throwIfNotFound, mustBeInSameType);

        public static int GetBlockIndex(Type blockType, bool throwIfNotFound = false, bool mustBeInSameType = false) {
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

        public static Block GetBlockGeneral<T>(bool throwIfNotFound = false) where T : Block {
            int blockIndex = GetBlockIndex<T>(throwIfNotFound);
            if (blockIndex >= 0
                && blockIndex < Blocks.Length) {
                return Blocks[blockIndex];
            }
            return null;
        }

        public static Block GetBlock(string BlockName, bool throwIfNotFound = false) {
            int blockIndex = GetBlockIndex(BlockName, throwIfNotFound);
            if (blockIndex >= 0
                && blockIndex < Blocks.Length) {
                return Blocks[blockIndex];
            }
            return null;
        }

        public static T GetBlock<T>(bool throwIfNotFound = false, bool mustBeInSameType = false) where T : Block {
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

        public static Block GetBlock(Type blockType, bool throwIfNotFound = false, bool mustBeInSameType = false) {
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

        public static void InitializeBlocks(SubsystemBlocksManager world) => InitializeBlocks(world, null);

        internal static void InitializeBlocks(SubsystemBlocksManager world, Action<IReadOnlyList<BlockRegistration>> validate) {
            BlockRegistryLoadResult loaded = BlockRegistryLoader.Prepare(world, BlockTypeToOriginalIndex, validate);

            // 配置与引用全部通过校验后，再替换运行时表。
            BlockRegistrySnapshot snapshot = BuildSnapshot(loaded);
            PublishBlocks(snapshot);
            world?.CaptureBlockIds(m_current.BlockIdsByIndex);
            RegistryChanged?.Invoke();
        }

        private static BlockRegistrySnapshot BuildSnapshot(BlockRegistryLoadResult loaded) {
            BlockRegistration[] byIndex = loaded.Assignments;
            Block[] blocks = new Block[byIndex.Length];
            FluidBlock[] fluidBlocks = new FluidBlock[byIndex.Length];
            Dictionary<string, int> blockNameToIndex = new();
            Dictionary<Type, int> blockTypeToIndex = new();
            Dictionary<Type, int> blockTypeToOriginalIndex = new(BlockTypeToOriginalIndex);
            string[] resourceIds = new string[byIndex.Length];
            Block air = byIndex[BuiltInBlocks.Air]?.Block;
            for (int index = 0; index < byIndex.Length; index++) {
                BlockRegistration registration = byIndex[index];
                blocks[index] = registration?.Block ?? air;
                fluidBlocks[index] = registration?.Block as FluidBlock;
                if (registration != null) {
                    resourceIds[index] = registration.ResourceId;
                    AddTypeBinding(registration);
                }
            }

            List<string> categories = [];
            foreach (string category in loaded.Categories) {
                if (!categories.Contains(category)) {
                    categories.Add(category);
                }
            }
            return new(
                blocks,
                fluidBlocks,
                blockNameToIndex,
                blockTypeToIndex,
                blockTypeToOriginalIndex,
                loaded.Indices,
                resourceIds,
                categories,
                loaded.Recipes
            );

            void AddTypeBinding(BlockRegistration registration) {
                Block block = registration.Block;
                Type type = block.GetType();
                if (registration.Definition != null) {
                    // 共享形状对应多个资源。只有显式绑定才允许按类型查找。
                    if (registration.HasTypeBinding) {
                        blockNameToIndex.TryAdd(type.Name, block.BlockIndex);
                        blockTypeToIndex.TryAdd(type, block.BlockIndex);
                    }
                    return;
                }

                blockNameToIndex[type.Name] = block.BlockIndex;
                blockTypeToIndex[type] = block.BlockIndex;
                blockTypeToOriginalIndex.TryAdd(type, registration.OriginalIndex);
                if (registration.LegacyIndexField is { IsLiteral: false } indexField) {
                    try {
                        indexField.SetValue(null, block.BlockIndex);
                    }
                    catch (Exception exception) {
                        Log.Error($"Failed to set Index on '{type.AssemblyQualifiedName}': {exception}");
                    }
                }
            }
        }

        private static void PublishBlocks(BlockRegistrySnapshot snapshot) {
            m_current = snapshot;
            if (ModsManager.SurvivalCraftModEntity is { } builtIn && ModsManager.ModList.Contains(builtIn)) {
                BuiltInBlocks.Bind(snapshot.BlockIndicesById);
            }
        }

        public static void PostProcessBlocksLoad() {
            PlantsManager.Initialize();
            for (int index = 0; index < Blocks.Length; index++) {
                if (GetBlockId(index) == null) {
                    continue;
                }
                Block block = Blocks[index];
                try {
                    block.Initialize();
                }
                catch (Exception e) {
                    LoadingScreen.Warning($"Loading Block {block.GetType().Name} error.\n{e}");
                }
                foreach (int value in block.GetCreativeValues()) {
                    string category = block.GetCategory(value);
                    AddCategory(category);
                }
            }
            ModsManager.HookAction(
                "BlocksInitalized",
                modLoader => {
                    modLoader.BlocksInitalized();
                    return false;
                }
            );
        }

        public static void AddCategory(string category) {
            if (!Categories.Contains(category)) {
                Categories.Add(category);
            }
        }

        public static Block[] FindBlocksByCraftingId(string craftingId) {
            List<Block> blocks = [];
            foreach (Block c in Blocks) {
                if (c.MatchCrafingId(craftingId)) {
                    blocks.Add(c);
                }
            }
            return blocks.ToArray();
        }
    }
}
