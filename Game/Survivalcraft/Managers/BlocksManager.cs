using System.Reflection;
using Engine;
using Engine.Graphics;
using Engine.Media;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public static class BlocksManager {
        public struct ImageExtrusionKey {
            public Image Image;

            public int Slot;

            public override int GetHashCode() => Image.GetHashCode() ^ Slot.GetHashCode();

            public override bool Equals(object obj) {
                if (obj != null) {
                    ImageExtrusionKey imageExtrusionKey = (ImageExtrusionKey)obj;
                    if (imageExtrusionKey.Image == Image) {
                        return imageExtrusionKey.Slot == Slot;
                    }
                }
                return false;
            }
        }

        public static Block[] m_blocks = new Block[Terrain.ContentsMask + 1];

        public static FluidBlock[] m_fluidBlocks = new FluidBlock[Terrain.ContentsMask + 1];

        public static List<string> m_categories = [];

        public static DrawBlockEnvironmentData m_defaultEnvironmentData = new();

        public static Vector4[] m_slotTexCoords = [];

        public static Dictionary<ImageExtrusionKey, BlockMesh> m_imageExtrusionsCache = [];

        public static Block[] Blocks => m_blocks;

        public static FluidBlock[] FluidBlocks => m_fluidBlocks;

        public static Dictionary<string, int> BlockNameToIndex = new();
        public static Dictionary<Type, int> BlockTypeToIndex = new();
        private static Dictionary<string, int> m_blockIndicesById = new(StringComparer.Ordinal);
        private static string[] m_blockIdsByIndex = new string[Terrain.ContentsMask + 1];
        internal static IReadOnlyList<YamlCraftingRecipes.ResolvedRecipe> BlockRecipes { get; private set; } = [];

        public static ReadOnlyList<string> Categories => new(m_categories);

        [Obsolete("Use BlockTypeToOriginalIndex.")]
        public static int[] m_originalBlockIndex = new int[Terrain.ContentsMask + 1];

        public static Dictionary<Type, int> BlockTypeToOriginalIndex = new();

        public static bool DrawImageExtrusionEnabled = true;

        public static void Initialize() {
            GameManager.ProjectDisposed += delegate { m_imageExtrusionsCache.Clear(); };
            GameManager.ProjectDisposed += delegate { m_blockDrawDemandCache.Clear(); };
            BlockTextureAtlas.Load(ContentManager.GetStream(BlocksTexturesManager.DefaultAtlasAsset + ".json")
                ?? throw new InvalidDataException("Missing generated block atlas layout."));
            CalculateSlotTexCoordTables();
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
            BlockRegistration[] registrations = DiscoverBlocks(world).ToArray();
            Dictionary<string, BlockRegistration> byId = IndexResourceIds(registrations);
            world?.CallAllocate();
            BlockRegistration[] byIndex = BlockIndexAllocator.Assign(registrations, byId, world?.SavedBlockIds, GameManager.IsNetworkProject);
            Dictionary<string, int> indices = byId.ToDictionary(pair => pair.Key, pair => pair.Value.Block.BlockIndex, StringComparer.Ordinal);
            int IndexOf(string id) => indices.GetValueOrDefault(id, -1);

            foreach (BlockRegistration registration in registrations) {
                registration.ResolveReferences?.Invoke(IndexOf);
            }
            var (categories, recipes) = BlockDefinitionLoader.Prepare(registrations, IndexOf);
            validate?.Invoke(registrations);

            // 配置与引用全部通过校验后，再替换运行时表。
            PublishBlocks(byIndex, indices, categories, recipes);
            world?.CaptureBlockIds(m_blockIdsByIndex);
        }

        private static IEnumerable<BlockRegistration> DiscoverBlocks(SubsystemBlocksManager world) {
            SurvivalCraftModEntity builtIn = ModsManager.SurvivalCraftModEntity;
            foreach (ModEntity mod in ModsManager.ModList) {
                if (ReferenceEquals(mod, builtIn)) {
                    foreach (BlockRegistration registration in ReadYamlBlocks(mod, builtIn.PrepareBlockDefinitions(),
                        ResourceBindings.BlockTypes, world, isBuiltIn: true)) {
                        yield return registration;
                    }
                    continue;
                }

                ModBlockDefinitions definitions = mod.BlockDefinitions ??= ModBlockDefinitions.Read(mod);
                foreach (BlockRegistration registration in ReadYamlBlocks(mod, definitions.Definitions, definitions.Bindings, world, isBuiltIn: false)) {
                    yield return registration;
                }
                foreach (Type type in mod.BlockTypes) {
                    if (!definitions.BoundTypes.Contains(type) && ReadCodeBlock(type, mod, world) is BlockRegistration registration) {
                        yield return registration;
                    }
                }
            }
        }

        private static IEnumerable<BlockRegistration> ReadYamlBlocks(ModEntity mod, IReadOnlyList<YamlBlockDefinition> definitions,
            IReadOnlyDictionary<string, Type> bindings, SubsystemBlocksManager world, bool isBuiltIn) {
            foreach (YamlBlockDefinition definition in definitions) {
                Block block = definition.CreateBlock(bindings, out Action<Func<string, int>> resolveReferences);
                block.RegisteredResourceId = definition.Id;
                block.BlockIndex = definition.Id == BuiltInBlocks.AirId ? BuiltInBlocks.Air : -1;
                if (!block.ShouldBeAddedToProject(world)) {
                    continue;
                }

                int originalIndex = block.BlockIndex;
                block.BlockIndex = -1;
                yield return new BlockRegistration(block, definition.Id, mod.modInfo?.PackageName, originalIndex) {
                    Definition = definition,
                    ResolveReferences = resolveReferences,
                    IsBuiltIn = isBuiltIn,
                    HasTypeBinding = bindings.ContainsKey(definition.Id)
                };
            }
        }

        private static BlockRegistration ReadCodeBlock(Type type, ModEntity mod, SubsystemBlocksManager world) {
#pragma warning disable IL2072
            Block block = (Block)Activator.CreateInstance(type);
            FieldInfo indexField = type.GetRuntimeFields().FirstOrDefault(field =>
                field.Name == "Index" && field.IsPublic && field.IsStatic);
#pragma warning restore IL2072
            if (block == null) {
                return null;
            }
            if (indexField?.FieldType != typeof(int)) {
                indexField = null;
            }
            block.BlockIndex = indexField == null ? -1 : BlockTypeToOriginalIndex.GetValueOrDefault(type, (int)indexField.GetValue(null)!);
            if (!block.ShouldBeAddedToProject(world)) {
                return null;
            }

            string resourceId = block.ResourceId;
            if (string.IsNullOrEmpty(resourceId) || resourceId.Any(char.IsWhiteSpace)) {
                throw new InvalidDataException($"Block '{type.FullName}' must declare a resource ID.");
            }
            string packageName = mod.modInfo?.PackageName;
            if (string.IsNullOrEmpty(packageName)) {
                packageName = type.Assembly.GetName().Name;
            }
            int originalIndex = block.BlockIndex;
            bool requestsFixedIndex = !block.IsIndexDynamic;
            block.RegisteredResourceId = resourceId;
            block.BlockIndex = -1;
            return new BlockRegistration(block, resourceId, packageName, originalIndex) {
                RequestsFixedIndex = requestsFixedIndex,
                LegacyIndexField = indexField
            };
        }

        private static Dictionary<string, BlockRegistration> IndexResourceIds(IReadOnlyList<BlockRegistration> registrations) {
            Dictionary<string, BlockRegistration> byId = new(StringComparer.Ordinal);
            foreach (BlockRegistration registration in registrations) {
                if (!byId.TryAdd(registration.ResourceId, registration)) {
                    BlockRegistration previous = byId[registration.ResourceId];
                    throw new InvalidDataException(
                        $"Duplicate block resource ID '{registration.ResourceId}' in '{previous.PackageName}' and '{registration.PackageName}'.");
                }
            }
            foreach (BlockRegistration registration in registrations) {
                if (registration.Definition is not { } definition) {
                    continue;
                }
                foreach (string formerId in definition.GetFormerIds()) {
                    if (!byId.TryAdd(formerId, registration)) {
                        throw new InvalidDataException($"{definition.Location}: FormerIds entry '{formerId}' is already registered.");
                    }
                }
            }
            return byId;
        }

        private static void PublishBlocks(BlockRegistration[] byIndex, Dictionary<string, int> indices, string[] categories,
            YamlCraftingRecipes.ResolvedRecipe[] recipes) {
            BlockNameToIndex.Clear();
            BlockTypeToIndex.Clear();
            string[] resourceIds = new string[byIndex.Length];
            Block air = byIndex[BuiltInBlocks.Air]?.Block;
            for (int index = 0; index < byIndex.Length; index++) {
                BlockRegistration registration = byIndex[index];
                m_blocks[index] = registration?.Block ?? air;
                m_fluidBlocks[index] = registration?.Block as FluidBlock;
                if (registration != null) {
                    resourceIds[index] = registration.ResourceId;
                    PublishTypeBinding(registration);
                }
            }
            m_blockIndicesById = indices;
            m_blockIdsByIndex = resourceIds;
            if (ModsManager.SurvivalCraftModEntity is { } builtIn && ModsManager.ModList.Contains(builtIn)) {
                BuiltInBlocks.Bind(indices);
            }

            m_categories.Clear();
            foreach (string category in categories) {
                AddCategory(category);
            }
            BlockRecipes = recipes;
        }

        private static void PublishTypeBinding(BlockRegistration registration) {
            Block block = registration.Block;
            Type type = block.GetType();
            if (registration.Definition != null) {
                // 共享形状对应多个资源。只有显式绑定才允许按类型查找。
                if (registration.HasTypeBinding) {
                    BlockNameToIndex.TryAdd(type.Name, block.BlockIndex);
                    BlockTypeToIndex.TryAdd(type, block.BlockIndex);
                }
                return;
            }

            BlockNameToIndex[type.Name] = block.BlockIndex;
            BlockTypeToIndex[type] = block.BlockIndex;
            BlockTypeToOriginalIndex.TryAdd(type, registration.OriginalIndex);
            if (registration.LegacyIndexField is { IsLiteral: false } indexField) {
                try {
                    indexField.SetValue(null, block.BlockIndex);
                }
                catch (Exception exception) {
                    Log.Error($"Failed to set Index on '{type.AssemblyQualifiedName}': {exception}");
                }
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

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Vector3 size,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                1f,
                ref matrix,
                color,
                topColor,
                environmentData,
                environmentData.SubsystemTerrain != null
                    ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                    : BlocksTexturesManager.DefaultBlocksTexture
            );
        }

        // 绘制与预扩容使用同一批次键，确保预留容量能被实际批次使用。
        public static TexturedBatch3D GetTexturedBatch(PrimitivesRenderer3D primitivesRenderer, Texture2D texture, TexturedBatchKey batchKey) =>
            primitivesRenderer.TexturedBatch(
                texture,
                batchKey.UseAlphaTest,
                batchKey.Layer,
                batchKey.DepthStencilState,
                batchKey.RasterizerState,
                batchKey.BlendState,
                batchKey.SamplerState
            );

        static readonly Dictionary<int, BlockDrawDemand> m_blockDrawDemandCache = [];

        public static BlockDrawDemand GetBlockDrawDemand(int value, SubsystemTerrain subsystemTerrain) {
            if (!m_blockDrawDemandCache.TryGetValue(value, out BlockDrawDemand demand)) {
                Block block = Blocks[Terrain.ExtractContents(value)];
                demand = block?.GetDrawDemand(value, subsystemTerrain);
                m_blockDrawDemandCache[value] = demand;
            }
            return demand;
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Vector3 size,
            float height,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                height,
                ref matrix,
                color,
                topColor,
                environmentData,
                environmentData.SubsystemTerrain != null
                    ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                    : BlocksTexturesManager.DefaultBlocksTexture
            );
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Vector3 size,
            float height,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData,
            Texture2D texture) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, TexturedBatchKey.Cube);
            float s = LightingManager.LightIntensityByLightValue[environmentData.Light];
            color = Color.MultiplyColorOnlyNotSaturated(color, s);
            topColor = Color.MultiplyColorOnlyNotSaturated(topColor, s);
            Vector3 translation = matrix.Translation;
            Vector3 vector = matrix.Right * size.X;
            Vector3 v = matrix.Up * size.Y * height;
            Vector3 v2 = matrix.Forward * size.Z;
            Vector3 v3 = translation + 0.5f * (-vector - v - v2);
            Vector3 v4 = translation + 0.5f * (vector - v - v2);
            Vector3 v5 = translation + 0.5f * (-vector + v - v2);
            Vector3 v6 = translation + 0.5f * (vector + v - v2);
            Vector3 v7 = translation + 0.5f * (-vector - v + v2);
            Vector3 v8 = translation + 0.5f * (vector - v + v2);
            Vector3 v9 = translation + 0.5f * (-vector + v + v2);
            Vector3 v10 = translation + 0.5f * (vector + v + v2);
            if (environmentData.ViewProjectionMatrix.HasValue) {
                Matrix m = environmentData.ViewProjectionMatrix.Value;
                Vector3.Transform(ref v3, ref m, out v3);
                Vector3.Transform(ref v4, ref m, out v4);
                Vector3.Transform(ref v5, ref m, out v5);
                Vector3.Transform(ref v6, ref m, out v6);
                Vector3.Transform(ref v7, ref m, out v7);
                Vector3.Transform(ref v8, ref m, out v8);
                Vector3.Transform(ref v9, ref m, out v9);
                Vector3.Transform(ref v10, ref m, out v10);
            }
            int num = Terrain.ExtractContents(value);
            Block block = Blocks[num];
            Vector4 vector2;
            int textureSlotCount = BlockTextureAtlas.UsesAtlas(texture) ? 0 : block.GetTextureSlotCount(value);
            int textureSlot = block.GetFaceTextureSlot(0, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Forward)),
                p1: v3,
                p2: v5,
                p3: v6,
                p4: v4,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(2, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(matrix.Forward)),
                p1: v7,
                p2: v8,
                p3: v10,
                p4: v9,
                texCoord1: new Vector2(vector2.Z, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.W),
                texCoord3: new Vector2(vector2.X, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.Y)
            );
            textureSlot = block.GetFaceTextureSlot(5, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Up)),
                p1: v3,
                p2: v4,
                p3: v8,
                p4: v7,
                texCoord1: new Vector2(vector2.X, vector2.Y),
                texCoord2: new Vector2(vector2.Z, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.W),
                texCoord4: new Vector2(vector2.X, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(4, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(topColor, LightingManager.CalculateLighting(matrix.Up)),
                p1: v5,
                p2: v9,
                p3: v10,
                p4: v6,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
            textureSlot = block.GetFaceTextureSlot(1, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnlyNotSaturated(color, LightingManager.CalculateLighting(-matrix.Right)),
                p1: v3,
                p2: v7,
                p3: v9,
                p4: v5,
                texCoord1: new Vector2(vector2.Z, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.W),
                texCoord3: new Vector2(vector2.X, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.Y)
            );
            textureSlot = block.GetFaceTextureSlot(3, value);
            vector2 = BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            vector2.W = MathUtils.Lerp(vector2.Y, vector2.W, height);
            texturedBatch3D.QueueQuad(
                color: Color.MultiplyColorOnly(color, LightingManager.CalculateLighting(matrix.Right)),
                p1: v4,
                p2: v6,
                p3: v10,
                p4: v8,
                texCoord1: new Vector2(vector2.X, vector2.W),
                texCoord2: new Vector2(vector2.X, vector2.Y),
                texCoord3: new Vector2(vector2.Z, vector2.Y),
                texCoord4: new Vector2(vector2.Z, vector2.W)
            );
        }

        public static void DrawCubeBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Vector3 size,
            ref Matrix matrix,
            Color color,
            Color topColor,
            DrawBlockEnvironmentData environmentData,
            Texture2D texture) {
            DrawCubeBlock(
                primitivesRenderer,
                value,
                size,
                1f,
                ref matrix,
                color,
                topColor,
                environmentData,
                texture
            );
        }

        public static void DrawFlatOrImageExtrusionBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            float size,
            ref Matrix matrix,
            Texture2D texture,
            Color color,
            bool isEmissive,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            if (DrawImageExtrusionEnabled
                && texture == null
                && !isEmissive
                && (environmentData.DrawBlockMode == DrawBlockMode.FirstPerson || environmentData.DrawBlockMode == DrawBlockMode.ThirdPerson)) {
                DrawImageExtrusionBlock(primitivesRenderer, value, size, ref matrix, color, environmentData);
            }
            else {
                DrawFlatBlock(
                    primitivesRenderer,
                    value,
                    size,
                    ref matrix,
                    texture,
                    color,
                    isEmissive,
                    environmentData
                );
            }
        }

        public static void DrawFlatBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            float size,
            ref Matrix matrix,
            Texture2D texture,
            Color color,
            bool isEmissive,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            int num = Terrain.ExtractContents(value);
            Block block = Blocks[num];
            Vector4 vector;
            texture ??= environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            int textureSlotCount = block.GetTextureSlotCount(value);
            int textureSlot = block.GetFaceTextureSlot(-1, value);
            vector = BlockTextureAtlas.UsesAtlas(texture)
                ? m_slotTexCoords[textureSlot]
                : BlockTextureAtlas.GetBounds(textureSlot, textureSlotCount);
            if (!isEmissive) {
                float s = LightingManager.LightIntensityByLightValue[environmentData.Light];
                color = Color.MultiplyColorOnly(color, s);
            }
            Vector3 translation = matrix.Translation;
            Vector3 vector2;
            Vector3 vector3;
            if (environmentData.BillboardDirection.HasValue) {
                vector2 = Vector3.Normalize(Vector3.Cross(environmentData.BillboardDirection.Value, Vector3.UnitY));
                vector3 = -Vector3.Normalize(Vector3.Cross(environmentData.BillboardDirection.Value, vector2));
            }
            else {
                vector2 = matrix.Right;
                vector3 = matrix.Up;
            }
            Vector3 v = translation + 0.85f * size * (-vector2 - vector3);
            Vector3 v2 = translation + 0.85f * size * (vector2 - vector3);
            Vector3 v3 = translation + 0.85f * size * (-vector2 + vector3);
            Vector3 v4 = translation + 0.85f * size * (vector2 + vector3);
            if (environmentData.ViewProjectionMatrix.HasValue) {
                Matrix m = environmentData.ViewProjectionMatrix.Value;
                Vector3.Transform(ref v, ref m, out v);
                Vector3.Transform(ref v2, ref m, out v2);
                Vector3.Transform(ref v3, ref m, out v3);
                Vector3.Transform(ref v4, ref m, out v4);
            }
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, TexturedBatchKey.Flat);
            texturedBatch3D.QueueQuad(
                v,
                v3,
                v4,
                v2,
                new Vector2(vector.X, vector.W),
                new Vector2(vector.X, vector.Y),
                new Vector2(vector.Z, vector.Y),
                new Vector2(vector.Z, vector.W),
                color
            );
            if (!environmentData.BillboardDirection.HasValue) {
                texturedBatch3D.QueueQuad(
                    v,
                    v2,
                    v4,
                    v3,
                    new Vector2(vector.X, vector.W),
                    new Vector2(vector.Z, vector.W),
                    new Vector2(vector.Z, vector.Y),
                    new Vector2(vector.X, vector.Y),
                    color
                );
            }
        }

        public static void DrawImageExtrusionBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            float size,
            ref Matrix matrix,
            Color color,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            int num = Terrain.ExtractContents(value);
            Block block = Blocks[num];
            try {
                Image image = environmentData.SubsystemTerrain != null
                    ? (Image)environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture.Tag
                    : (Image)BlocksTexturesManager.DefaultBlocksTexture.Tag;
                BlockMesh imageExtrusionBlockMesh = GetImageExtrusionBlockMesh(image, block.GetFaceTextureSlot(-1, value));
                DrawMeshBlock(primitivesRenderer, imageExtrusionBlockMesh, color, 1.7f * size, ref matrix, environmentData);
            }
            catch (Exception) {
                // ignored
            }
        }

        public static BlockMesh GetImageExtrusionBlockMesh(Image image, int slot) {
            ImageExtrusionKey imageExtrusionKey = default;
            imageExtrusionKey.Image = image;
            imageExtrusionKey.Slot = slot;
            if (!m_imageExtrusionsCache.TryGetValue(imageExtrusionKey, out BlockMesh value)) {
                value = new BlockMesh { UsesAtlasCoordinates = true };
                int num = (int)MathF.Round(m_slotTexCoords[slot].X * image.Width);
                int num2 = (int)MathF.Round(m_slotTexCoords[slot].Y * image.Height);
                int num3 = (int)MathF.Round(m_slotTexCoords[slot].Z * image.Width);
                int num4 = (int)MathF.Round(m_slotTexCoords[slot].W * image.Height);
                int num5 = MathUtils.Max(num3 - num, num4 - num2);
                value.AppendImageExtrusion(
                    image,
                    new Rectangle(num, num2, num3 - num, num4 - num2),
                    new Vector3(1f / num5, 1f / num5, 0.0833333358f),
                    Color.White,
                    0
                );
                m_imageExtrusionsCache.Add(imageExtrusionKey, value);
            }
            return value;
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                Color.White,
                size,
                ref matrix,
                environmentData
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData,
            GeometrySubsetType subsetType) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            Texture2D texture = environmentData.SubsystemTerrain != null
                ? environmentData.SubsystemTerrain.SubsystemAnimatedTextures.AnimatedBlocksTexture
                : BlocksTexturesManager.DefaultBlocksTexture;
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData,
                subsetType
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Texture2D texture,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            DrawMeshBlock(
                primitivesRenderer,
                blockMesh,
                texture,
                color,
                size,
                ref matrix,
                environmentData,
                GeometrySubsetType.AlphaTest
            );
        }

        public static void DrawMeshBlock(PrimitivesRenderer3D primitivesRenderer,
            BlockMesh blockMesh,
            Texture2D texture,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData,
            GeometrySubsetType subsetType) {
            environmentData = environmentData ?? m_defaultEnvironmentData;
            float num = LightingManager.LightIntensityByLightValue[environmentData.Light];
            Vector4 vector = new(color);
            Vector4 vector2 = new(new Vector3(vector.X, vector.Y, vector.Z) * num, vector.W);
            // 半透明网格只读深度，让前后表面继续参与混合。
            TexturedBatchKey batchKey = subsetType == GeometrySubsetType.Transparent
                ? TexturedBatchKey.MeshTransparent
                : TexturedBatchKey.MeshAlphaTest;
            TexturedBatch3D texturedBatch3D = GetTexturedBatch(primitivesRenderer, texture, batchKey);
            bool flag = false;
            Matrix m = !environmentData.ViewProjectionMatrix.HasValue ? matrix : matrix * environmentData.ViewProjectionMatrix.Value;
            if (size != 1f) {
                m = Matrix.CreateScale(size) * m;
            }
            if (m.M14 != 0f
                || m.M24 != 0f
                || m.M34 != 0f
                || m.M44 != 1f) {
                flag = true;
            }
            if (BlockTextureAtlas.UsesAtlas(texture)) {
                blockMesh = BlockTextureAtlas.GetPackedMesh(blockMesh);
            }
            int count = blockMesh.Vertices.Count;
            BlockMeshVertex[] array = blockMesh.Vertices.Array;
            int count2 = blockMesh.Indices.Count;
            int[] array2 = blockMesh.Indices.Array;
            DynamicArray<VertexPositionColorTexture> triangleVertices = texturedBatch3D.TriangleVertices;
            int count3 = triangleVertices.Count;
            int count4 = triangleVertices.Count;
            triangleVertices.Count += count;
            for (int i = 0; i < count; i++) {
                BlockMeshVertex blockMeshVertex = array[i];
                if (flag) {
                    Vector4 v2 = new(blockMeshVertex.Position, 1f);
                    Vector4.Transform(ref v2, ref m, out v2);
                    float num2 = 1f / v2.W;
                    blockMeshVertex.Position = new Vector3(v2.X * num2, v2.Y * num2, v2.Z * num2);
                }
                else {
                    Vector3.Transform(ref blockMeshVertex.Position, ref m, out blockMeshVertex.Position);
                }
                Color color2 = !blockMeshVertex.IsEmissive
                    ? new Color(
                        (byte)(blockMeshVertex.Color.R * vector2.X),
                        (byte)(blockMeshVertex.Color.G * vector2.Y),
                        (byte)(blockMeshVertex.Color.B * vector2.Z),
                        (byte)(blockMeshVertex.Color.A * vector2.W)
                    )
                    : new Color(
                        (byte)(blockMeshVertex.Color.R * vector.X),
                        (byte)(blockMeshVertex.Color.G * vector.Y),
                        (byte)(blockMeshVertex.Color.B * vector.Z),
                        (byte)(blockMeshVertex.Color.A * vector.W)
                    );
                triangleVertices.Array[count4++] = new VertexPositionColorTexture(
                    blockMeshVertex.Position,
                    color2,
                    blockMeshVertex.TextureCoordinates
                );
            }
            DynamicArray<int> triangleIndices = texturedBatch3D.TriangleIndices;
            int count5 = triangleIndices.Count;
            triangleIndices.Count += count2;
            for (int j = 0; j < count2; j++) {
                triangleIndices.Array[count5++] = count3 + array2[j];
            }
        }

        public static int DamageItem(int value, int damageCount, Entity owner = null) {
            int num = Terrain.ExtractContents(value);
            Block block = Blocks[num];
            int result = 0;
            bool skipVanilla = false;
            ModsManager.HookAction(
                "DamageItem",
                modLoader => {
                    result = modLoader.DamageItem(block, value, damageCount, owner, out skipVanilla);
                    return false;
                }
            );
            if (skipVanilla) {
                return result;
            }
            return BlockDurability.ApplyDamage(block, value, damageCount);
        }

        public static void CalculateSlotTexCoordTables() {
            Vector4[] coordinates = new Vector4[BlockTextureAtlas.SlotCount];
            for (int i = 0; i < coordinates.Length; i++) {
                coordinates[i] = TextureSlotToTextureCoords(i);
            }
            m_slotTexCoords = coordinates;
        }

        public static Vector4 TextureSlotToTextureCoords(int slot) {
            Vector4 bounds = BlockTextureAtlas.GetBounds(slot);
            float insetX = (bounds.Z - bounds.X) * 0.001f;
            float insetY = (bounds.W - bounds.Y) * 0.001f;
            return new Vector4(bounds.X + insetX, bounds.Y + insetY, bounds.Z - insetX, bounds.W - insetY);
        }

        public static Vector4[] GetslotTexCoords(int textureSlotCount) {
            int totalCount = textureSlotCount * textureSlotCount;
            Vector4[] slotTexCoords = new Vector4[totalCount];
            for (int i = 0; i < totalCount; i++) {
                int num = i % textureSlotCount;
                int num2 = i / textureSlotCount;
                float x = (num + 0.001f) / textureSlotCount;
                float y = (num2 + 0.001f) / textureSlotCount;
                float z = (num + 1 - 0.001f) / textureSlotCount;
                float w = (num2 + 1 - 0.001f) / textureSlotCount;
                slotTexCoords[i] = new Vector4(x, y, z, w);
            }
            return slotTexCoords;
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
