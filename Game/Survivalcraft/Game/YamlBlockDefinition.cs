using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using Engine;
using Engine.Serialization;
using GameEntitySystem;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlBlockDefinition(string id, YamlMappingNode properties, string source, string category, int order) {
        static readonly FrozenDictionary<string, PropertyInfo> s_groups = typeof(BlockProperties).GetProperties()
            .Where(property => property.IsDefined(typeof(BlockConfigAttribute)))
            .ToFrozenDictionary(property => property.Name, StringComparer.Ordinal);

        static readonly FrozenDictionary<Type, FrozenDictionary<string, PropertyInfo>> s_settings = s_groups.Values
            .ToFrozenDictionary(group => group.PropertyType, group => group.PropertyType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(setting => setting.SetMethod?.IsPublic == true)
                .ToFrozenDictionary(setting => setting.Name, StringComparer.Ordinal));

        public string Id => id;
        public string Source => source;
        internal int Order => order;
        internal string Location => $"{source}/{id}";

        public static IEnumerable<YamlBlockDefinition> Read(string content, string source, string category, int firstOrder) {
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1 || document.Documents[0].RootNode is not YamlMappingNode blocks) {
                throw new InvalidDataException($"{source}: expected a mapping of block IDs to properties.");
            }
            foreach ((YamlNode key, YamlNode value) in blocks.Children) {
                if (key is not YamlScalarNode { Value: string id } || !IsResourceId(id)
                    || value is not YamlMappingNode properties) {
                    throw new InvalidDataException($"{source}:{key.Start.Line}: expected a lowercase block ID, optionally qualified by a package name, and a property mapping.");
                }
                yield return new YamlBlockDefinition(id, properties, source, category, firstOrder++);
            }
        }

        internal static bool IsResourceId(string id) {
            string[] parts = id.Split(':');
            return parts.Length <= 2 && (parts.Length == 1 || (parts[0].Length > 0
                    && parts[0].All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-')))
                && parts[^1].Length > 0 && char.IsAsciiLetterLower(parts[^1][0])
                && parts[^1].All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
        }

        internal IEnumerable<string> GetFormerIds() {
            if (Get(properties, "FormerIds") is not { } node) {
                yield break;
            }
            if (node is not YamlSequenceNode ids) {
                throw new InvalidDataException($"{Location}: FormerIds must be a list of former block resource IDs.");
            }
            int separator = id.IndexOf(':');
            foreach (YamlNode item in ids.Children) {
                string formerId = Scalar(item);
                if (!IsResourceId(formerId) || formerId == BuiltInBlocks.AirId || id == BuiltInBlocks.AirId
                    || (separator < 0 ? formerId.Contains(':') : !formerId.StartsWith(id[..(separator + 1)], StringComparison.Ordinal))) {
                    throw new InvalidDataException($"{Location}: invalid FormerIds entry '{formerId}'. Keep former IDs in the same namespace.");
                }
                yield return formerId;
            }
        }

        public Block CreateBlock(IReadOnlyDictionary<string, Type> bindings, out Action<Func<string, int>> resolveReferences) {
            resolveReferences = null;
            if (Get(properties, "Kind") is not YamlNode kindNode) {
                if (Get(properties, "Parameters") != null) {
                    throw new InvalidDataException($"{Location}: Parameters requires Kind.");
                }
                if (!bindings.TryGetValue(id, out Type type)) {
                    throw new InvalidDataException($"{Location}: specify Kind or bind a specialized class with BlockId.");
                }
#pragma warning disable IL2072
                return (Block)Activator.CreateInstance(type);
#pragma warning restore IL2072
            }
            if (bindings.ContainsKey(id)) {
                throw new InvalidDataException($"{Location}: Kind conflicts with a specialized class.");
            }
            string kind = Scalar(kindNode);
            Dictionary<string, YamlNode> parameters = Get(properties, "Parameters") is YamlNode options
                ? Mapping(options).Children.ToDictionary(pair => Scalar(pair.Key), pair => pair.Value, StringComparer.Ordinal)
                : new(StringComparer.Ordinal);
            Block block = kind switch {
                "Cube" => new CubeBlock { Painting = ReadCubePaint() },
                "PaintedCube" => new PaintedCubeBlock(-1, Optional("PaintStateVersion", 1)),
                "Flat" => new FlatBlock(),
                "Cross" => new CrossBlock(),
                "Flower" => new FlowerBlock(),
                "Wood" => new WoodBlock(),
                "Stairs" => new StairsBlock(),
                "Slab" => new SlabBlock(-1, -1),
                "WireThrough" => new WireThroughBlock(),
                "Tool" => new ToolBlock(Required<string>("Model")),
                "Spear" => new SpearBlock(),
                "Furnace" => new FurnaceBlock(),
                "Chunk" => new ChunkBlock(
                    Matrix.CreateScale(Optional("Scale", 1f)) * Matrix.CreateRotationX(Optional("RotationX", 0f))
                        * Matrix.CreateRotationZ(Optional("RotationZ", 0f)),
                    Matrix.CreateScale(Optional("TextureScale", 1f)), Optional("Tint", Color.White), Optional("Smooth", false)),
                "Ingot" => new IngotBlock(Required<string>("Mesh")),
                "Food" => new FoodBlock(Required<string>("Model"), Matrix.Identity, Optional("Tint", Color.White), 0),
                "Door" => new DoorBlock(Required<string>("Model"), Required<float>("PivotDistance")),
                "Trapdoor" => new TrapdoorBlock(Required<string>("Model")),
                "Ladder" => new LadderBlock(Required<string>("Model"), Required<float>("Offset")),
                "PostedSign" => new PostedSignBlock(Required<string>("Model"), -1, -1),
                "AttachedSign" => new AttachedSignBlock(Required<string>("Model"), -1, -1),
                "Fence" => new FenceBlock(Required<string>("Model"), Optional("DoubleSided", false), Optional("AlphaTest", false),
                    -1, Optional("PostTint", Color.White), Optional("UnpaintedTint", Color.White)),
                "FenceGate" => new FenceGateBlock(Required<string>("Model"), Required<float>("PivotDistance"),
                    Optional("DoubleSided", false), Optional("AlphaTest", false), -1,
                    Optional("PostTint", Color.White), Optional("UnpaintedTint", Color.White)),
                "Keg" => new GunpowderKegBlock(Required<string>("Model"), Optional("Incendiary", false)),
                _ => throw new InvalidDataException($"{Location}: unknown block kind '{kind}'.")
            };
            if (block is SlabBlock slab) {
                string target = Required<string>("FullBlock");
                resolveReferences = indexOf => slab.m_fullBlockIndex = ResolveBlock(target, indexOf);
            }
            else if (block is FoodBlock food) {
                string target = Required<string>("SpoilsInto");
                int data = Optional("SpoilsIntoData", 0);
                if (data < 0 || Terrain.ExtractData(Terrain.MakeBlockValue(BuiltInBlocks.Air, 0, data)) != data) {
                    throw new InvalidDataException($"{Location}: SpoilsIntoData is outside the terrain format.");
                }
                resolveReferences = indexOf => food.m_rottenValue = Terrain.MakeBlockValue(ResolveBlock(target, indexOf), 0, data);
            }
            else if (block is PostedSignBlock posted) {
                string target = Required<string>("AttachedSign");
                resolveReferences = indexOf => posted.m_attachedSignBlockIndex = ResolveBlock(target, indexOf);
            }
            else if (block is AttachedSignBlock attached) {
                string target = Required<string>("PostedSign");
                resolveReferences = indexOf => attached.m_postedSignBlockIndex = ResolveBlock(target, indexOf);
            }
            if (parameters.Count > 0) {
                throw new InvalidDataException($"{Location}: unknown parameters for {kind}: {string.Join(", ", parameters.Keys)}.");
            }
            return block;

            CubePaint ReadCubePaint() => parameters.ContainsKey("PaintStateVersion")
                ? new CubePaint(Required<int>("PaintStateVersion"))
                : null;

            T Required<T>(string name) => parameters.Remove(name, out YamlNode value)
                ? (T)ConvertValue(value, typeof(T), $"Parameters.{name}")
                : throw new InvalidDataException($"{Location}: {kind} requires Parameters.{name}.");

            T Optional<T>(string name, T fallback) => parameters.Remove(name, out YamlNode value)
                ? (T)ConvertValue(value, typeof(T), $"Parameters.{name}")
                : fallback;
        }

        public void Apply(Block block, IReadOnlyList<string> categories, YamlCraftingRecipes recipes, YamlBlockDrops drops,
            YamlEggTypes eggTypes, IReadOnlyDictionary<string, Type> subsystemMounts) {
            BlockProperties configuration = new() {
                Catalog = new() { Category = category, Order = order }
            };
            foreach ((YamlNode sectionKey, YamlNode section) in properties.Children) {
                string name = Scalar(sectionKey);
                switch (name) {
                    case "Kind":
                    case "Parameters":
                    case "EggTypes":
                    case "Recipes":
                    case "FormerIds":
                        continue;
                }
                if (!s_groups.TryGetValue(name, out PropertyInfo group)) {
                    throw new InvalidDataException($"{Location}: unknown block section '{name}'.");
                }
                object settings = group.GetValue(configuration);
                foreach ((YamlNode fieldKey, YamlNode value) in Mapping(section).Children) {
                    string fieldName = Scalar(fieldKey);
                    if (name == "Appearance" && BlockTextureFields.IsTextureField(fieldName)) {
                        foreach (BlockTextureBinding binding in BlockTextureFields.Read(fieldName, value)) {
                            block.Textures.Bind(binding, BlockTextureAtlas.GetSlot(binding.Id));
                        }
                        continue;
                    }
                    if (name == "Mining" && fieldName == "Drops") {
                        continue;
                    }
                    if (!s_settings[group.PropertyType].TryGetValue(fieldName, out PropertyInfo setting)) {
                        throw new InvalidDataException($"{Location}: unknown field '{name}.{fieldName}'.");
                    }
                    if (name == "Interaction" && fieldName == nameof(BlockProperties.InteractionSettings.Behaviors)) {
                        setting.SetValue(settings, ReadBehaviors(value, subsystemMounts));
                    }
                    else if (value is not YamlScalarNode { Value: "" }) {
                        setting.SetValue(settings, ConvertValue(value, setting.PropertyType, $"{name}.{fieldName}"));
                    }
                }
            }
            if (!categories.Contains(configuration.Catalog.Category)) {
                throw new InvalidDataException($"{Location}: unknown catalog category '{configuration.Catalog.Category}'.");
            }
            block.ValidateDurability(configuration.Tool.Durability, Location);
            block.Properties = configuration;
            YamlNode mining = Get(properties, "Mining");
            drops.Add(block, mining == null ? null : Get(Mapping(mining), "Drops"), Location);
            eggTypes.Add(block, Get(properties, "EggTypes"), Location);
            if (Get(properties, "Recipes") is YamlNode recipeList) {
                recipes.Add(id, block, recipeList, source);
            }
        }

        internal static IReadOnlyDictionary<string, Type> GetSubsystemMountTypes(GameDatabase database) {
            var project = database.Database.FindDatabaseObject(WorldsManager.WorldProjectTemplateName, database.ProjectTemplateType, true);
            return project.GetEffectiveNestingChildren(database.MemberSubsystemTemplateType, true).ToDictionary(
                member => member.Name,
                member => TypeCache.FindType(member.GetNestedValue<string>("Class"), false, false),
                StringComparer.Ordinal
            );
        }

        ImmutableArray<string> ReadBehaviors(YamlNode node, IReadOnlyDictionary<string, Type> subsystemMounts) {
            if (node is not YamlSequenceNode sequence) {
                throw new InvalidDataException($"{Location}:{node.Start.Line}: Interaction.Behaviors must be a list of subsystem mount names.");
            }
            ImmutableArray<string>.Builder behaviors = ImmutableArray.CreateBuilder<string>(sequence.Children.Count);
            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (YamlNode entry in sequence.Children) {
                string location = $"{Location}:{entry.Start.Line}: Interaction.Behaviors";
                if (entry is not YamlScalarNode { Value: string name } || string.IsNullOrWhiteSpace(name)) {
                    throw new InvalidDataException($"{location} requires a nonempty subsystem mount name.");
                }
                if (!seen.Add(name)) {
                    throw new InvalidDataException($"{location} contains duplicate behavior '{name}'.");
                }
                if (!subsystemMounts.TryGetValue(name, out Type type)) {
                    throw new InvalidDataException($"{location} references unknown subsystem mount '{name}'.");
                }
                if (!typeof(SubsystemBlockBehavior).IsAssignableFrom(type)) {
                    throw new InvalidDataException($"{location} references '{name}', which must be a SubsystemBlockBehavior.");
                }
                behaviors.Add(name);
            }
            return behaviors.MoveToImmutable();
        }

        public static string[] ReadCategories(string content, string source) {
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1 || document.Documents[0].RootNode is not YamlMappingNode { Children.Count: 1 } root
                || Get(root, "Categories") is not YamlSequenceNode sequence || sequence.Children.Count == 0) {
                throw new InvalidDataException($"{source}: expected a nonempty Categories sequence.");
            }
            HashSet<string> seen = new(StringComparer.Ordinal);
            return sequence.Children.Select(node => node is YamlScalarNode { Value: string value } && value.Length > 0 && seen.Add(value)
                ? value
                : throw new InvalidDataException($"{source}:{node.Start.Line}: expected a unique category name.")).ToArray();
        }

        int ResolveBlock(string target, Func<string, int> indexOf) {
            int index = indexOf(target == "self" ? id : target);
            return index >= 0 ? index : throw new InvalidDataException($"{Location}: unknown block ID '{target}'.");
        }

        static YamlNode Get(YamlMappingNode mapping, string key) => mapping.Children.TryGetValue(new YamlScalarNode(key), out YamlNode value) ? value : null;

        string Scalar(YamlNode node) => node is YamlScalarNode { Value: string value }
            ? value : throw new InvalidDataException($"{Location}:{node.Start.Line}: expected a scalar.");

        YamlMappingNode Mapping(YamlNode node) => node as YamlMappingNode
            ?? throw new InvalidDataException($"{Location}:{node.Start.Line}: expected a mapping.");

        object ConvertValue(YamlNode node, Type type, string field) {
            string text = node is YamlSequenceNode sequence && (type == typeof(Vector3) || type == typeof(Color))
                ? string.Join(",", sequence.Children.Select(Scalar))
                : Scalar(node);
            if (HumanReadableConverter.TryConvertFromString(type, text, out object value)) {
                return value;
            }
            throw new InvalidDataException($"{Location}:{node.Start.Line}: invalid {type.Name} for '{field}': '{text}'.");
        }
    }
}
