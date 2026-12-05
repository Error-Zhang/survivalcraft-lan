using System.Reflection;
using Engine;
using TemplatesDatabase;

namespace Game {
    public static class BlocksManager {
        public static Block[] m_blocks = new Block[Terrain.ContentsMask + 1];

        public static FluidBlock[] m_fluidBlocks = new FluidBlock[Terrain.ContentsMask + 1];

        public static List<string> m_categories = [];

        public static Block[] Blocks => m_blocks;

        public static FluidBlock[] FluidBlocks => m_fluidBlocks;

        public static Dictionary<string, int> BlockNameToIndex = new();
        public static Dictionary<Type, int> BlockTypeToIndex = new();
        private static Dictionary<string, int> m_blockIndicesById = new(StringComparer.Ordinal);
        private static string[] m_blockIdsByIndex = new string[Terrain.ContentsMask + 1];
        internal static IReadOnlyList<YamlCraftingRecipes.ResolvedRecipe> BlockRecipes { get; private set; } = [];
        internal static event Action RegistryChanged;

        public static ReadOnlyList<string> Categories => new(m_categories);

        [Obsolete("Use BlockTypeToOriginalIndex.")]
        public static int[] m_originalBlockIndex = new int[Terrain.ContentsMask + 1];

        public static Dictionary<Type, int> BlockTypeToOriginalIndex = new();

        public static void Initialize() {
            InitializeBlocks(null);
            PostProcessBlocksLoad();
        }

        public static void InitializeCategories() => m_categories.Clear();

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
            if (m_blockIndicesById.TryGetValue(blockId, out int index)) {
                return index;
            }
            if (throwIfNotFound) {
                throw new KeyNotFoundException($"Block with resource ID <{blockId}> is not found.");
            }
            return -1;
        }

        internal static ValuesDictionary SaveCurrentBlockIds() => SubsystemBlocksManager.WriteBlockIds(m_blockIdsByIndex);

        public static string GetBlockId(int index) =>
            (uint)index < m_blockIdsByIndex.Length ? m_blockIdsByIndex[index] : null;

        public static int GetBlockIndex<T>(bool throwIfNotFound = false, bool mustBeInSameType = false) where T : Block =>
            GetBlockIndex(typeof(T), throwIfNotFound, mustBeInSameType);

        public static int GetBlockIndex(Type blockType, bool throwIfNotFound = false, bool mustBeInSameType = false) {
            int blockIndexByType = BlockTypeToIndex.GetValueOrDefault(blockType, -1);
            if (blockIndexByType >= 0
                && blockIndexByType < m_blocks.Length) {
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
                && blockIndex < m_blocks.Length) {
                return Blocks[blockIndex];
            }
            return null;
        }

        public static Block GetBlock(string BlockName, bool throwIfNotFound = false) {
            int blockIndex = GetBlockIndex(BlockName, throwIfNotFound);
            if (blockIndex >= 0
                && blockIndex < m_blocks.Length) {
                return m_blocks[blockIndex];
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
            world?.CaptureBlockIds(m_blockIdsByIndex);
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
            m_blocks = snapshot.Blocks;
            m_fluidBlocks = snapshot.FluidBlocks;
            BlockNameToIndex = snapshot.BlockNameToIndex;
            BlockTypeToIndex = snapshot.BlockTypeToIndex;
            BlockTypeToOriginalIndex = snapshot.BlockTypeToOriginalIndex;
            m_blockIndicesById = snapshot.BlockIndicesById;
            m_blockIdsByIndex = snapshot.BlockIdsByIndex;
            m_categories = snapshot.Categories;
            BlockRecipes = snapshot.Recipes;
            if (ModsManager.SurvivalCraftModEntity is { } builtIn && ModsManager.ModList.Contains(builtIn)) {
                BuiltInBlocks.Bind(snapshot.BlockIndicesById);
            }
        }

        public static void PostProcessBlocksLoad() {
            PlantsManager.Initialize();
            for (int index = 0; index < m_blocks.Length; index++) {
                if (m_blockIdsByIndex[index] == null) {
                    continue;
                }
                Block block = m_blocks[index];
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
            if (!m_categories.Contains(category)) {
                m_categories.Add(category);
            }
        }

        [Obsolete("Use BlocksManager.GetBlock() instead.")]
        public static Block FindBlockByTypeName(string typeName, bool throwIfNotFound) {
            Block block = GetBlock(typeName);
            if (block == null && throwIfNotFound) {
                throw new InvalidOperationException(string.Format(LanguageControl.Get("BlocksManager", 1), typeName));
            }
            return block;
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

        [Obsolete("Use BlocksManager.GetBlock() instead.")]
        public static Block GetBlockInMod(string ModSpace, string TypeFullName) {
            if (ModsManager.GetModEntity(ModSpace, out ModEntity modEntity)) {
                Type type = modEntity.BlockTypes.Find(p => p.Name == TypeFullName);
                Block block = GetBlock(type, false, true);
                if (block != null) {
                    return block;
                }
            }
            return null;
        }
    }
}
