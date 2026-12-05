using System.Reflection;

namespace Game {
    internal sealed record BlockRegistryLoadResult(
        BlockRegistration[] Assignments,
        Dictionary<string, int> Indices,
        string[] Categories,
        YamlCraftingRecipes.ResolvedRecipe[] Recipes);

    internal static class BlockRegistryLoader {
        internal static BlockRegistryLoadResult Prepare(SubsystemBlocksManager world,
            IReadOnlyDictionary<Type, int> originalIndices, Action<IReadOnlyList<BlockRegistration>> validate) {
            BlockRegistration[] registrations = DiscoverBlocks(world, originalIndices).ToArray();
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
            return new(byIndex, indices, categories, recipes);
        }

        private static IEnumerable<BlockRegistration> DiscoverBlocks(SubsystemBlocksManager world,
            IReadOnlyDictionary<Type, int> originalIndices) {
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
                    if (!definitions.BoundTypes.Contains(type) && ReadCodeBlock(type, mod, world, originalIndices) is BlockRegistration registration) {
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

        private static BlockRegistration ReadCodeBlock(Type type, ModEntity mod, SubsystemBlocksManager world,
            IReadOnlyDictionary<Type, int> originalIndices) {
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
            block.BlockIndex = indexField == null ? -1 : originalIndices.GetValueOrDefault(type, (int)indexField.GetValue(null)!);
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
    }
}
