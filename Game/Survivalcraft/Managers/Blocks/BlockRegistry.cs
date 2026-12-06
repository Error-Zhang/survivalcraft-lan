using System.Collections.Frozen;
using System.Collections.Immutable;
using Engine;

namespace Game {
    public static class BlockRegistry {
        static volatile BlockRegistrySnapshot m_current = BlockRegistrySnapshot.Empty;

        public static BlockRegistrySnapshot Current => m_current;

        internal static event Action RegistryChanged;

        internal static void Initialize() {
            InitializeBlocks(null);
            PostProcessBlocksLoad();
        }

        public static void InitializeBlocks(SubsystemBlocksManager world) => InitializeBlocks(world, null);

        internal static void InitializeBlocks(SubsystemBlocksManager world, Action<IReadOnlyList<BlockRegistration>> validate) {
            BlockRegistryLoadResult loaded = BlockRegistryLoader.Prepare(world, Current.BlockTypeToOriginalIndex, validate);

            // 配置与引用全部通过校验后，再替换运行时表。
            BlockRegistrySnapshot snapshot = BuildSnapshot(loaded);
            UpdateCodeBlockIndices(loaded.Assignments);
            world?.CaptureBlockRegistry(snapshot);
            m_current = snapshot;
            RegistryChanged?.Invoke();
        }

        private static BlockRegistrySnapshot BuildSnapshot(BlockRegistryLoadResult loaded) {
            BlockRegistration[] byIndex = loaded.Assignments;
            Block[] blocks = new Block[byIndex.Length];
            FluidBlock[] fluidBlocks = new FluidBlock[byIndex.Length];
            Dictionary<string, int> blockNameToIndex = new();
            Dictionary<Type, int> blockTypeToIndex = new();
            Dictionary<Type, int> blockTypeToOriginalIndex = new(Current.BlockTypeToOriginalIndex);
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

            BuiltInBlocks.Indices builtIn = ModsManager.SurvivalCraftModEntity is { } builtInMod && ModsManager.ModList.Contains(builtInMod)
                ? new BuiltInBlocks.Indices(loaded.Indices)
                : BuiltInBlocks.Indices.Empty;
            return new(
                ImmutableArray.Create(blocks),
                ImmutableArray.Create(fluidBlocks),
                blockNameToIndex.ToFrozenDictionary(StringComparer.Ordinal),
                blockTypeToIndex.ToFrozenDictionary(),
                blockTypeToOriginalIndex.ToFrozenDictionary(),
                loaded.Indices.ToFrozenDictionary(StringComparer.Ordinal),
                ImmutableArray.Create(resourceIds),
                loaded.Categories.Distinct(StringComparer.Ordinal).ToImmutableArray(),
                ImmutableArray.Create(loaded.Recipes),
                builtIn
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
            }
        }

        private static void UpdateCodeBlockIndices(BlockRegistration[] assignments) {
            foreach (BlockRegistration registration in assignments) {
                if (registration?.LegacyIndexField is not { IsLiteral: false } indexField) {
                    continue;
                }
                try {
                    indexField.SetValue(null, registration.Block.BlockIndex);
                }
                catch (Exception exception) {
                    Log.Error($"Failed to set Index on '{registration.Block.GetType().AssemblyQualifiedName}': {exception}");
                }
            }
        }

        internal static void PostProcessBlocksLoad(SubsystemBlocksManager world = null) {
            BlockRegistrySnapshot snapshot = Current;
            List<string> categories = [.. snapshot.Categories];
            PlantsManager.Initialize();
            for (int index = 0; index < snapshot.Blocks.Length; index++) {
                if (snapshot.GetBlockId(index) == null) {
                    continue;
                }
                Block block = snapshot.Blocks[index];
                try {
                    block.Initialize();
                }
                catch (Exception e) {
                    LoadingScreen.Warning($"Loading Block {block.GetType().Name} error.\n{e}");
                }
                foreach (long value in block.GetCreativeValues()) {
                    string category = block.GetCategory(value);
                    if (!categories.Contains(category)) {
                        categories.Add(category);
                    }
                }
            }
            foreach (ModLoader loader in ModsManager.ModLoaders) {
                loader.ConfigureBlockCategories(categories);
            }
            if (!snapshot.Categories.SequenceEqual(categories)) {
                snapshot = snapshot with { Categories = categories.ToImmutableArray() };
                world?.CaptureBlockRegistry(snapshot);
                m_current = snapshot;
            }
            ModsManager.HookAction(
                "BlocksInitalized",
                modLoader => {
                    modLoader.BlocksInitalized();
                    return false;
                }
            );
        }

    }
}
