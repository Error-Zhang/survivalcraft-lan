using System.Globalization;
using Engine.Serialization;
using TemplatesDatabase;
using YamlDotNet.RepresentationModel;

namespace Game {
    public static class EntityResourceManager {
        private sealed class EntityResource {
            public string Inherit;
            public List<LootEntry> Loot = [];
            public List<LootEntry> LootOnFire = [];
            public Dictionary<string, float> FoodFactors = new(StringComparer.Ordinal);
            public bool LootDefined;
            public bool LootOnFireDefined;
            public bool FoodFactorsDefined;
        }

        private sealed class LootEntry {
            public string BlockId;
            public int Data;
            public int MinCount;
            public int MaxCount;
            public float Probability;
        }

        private static readonly Dictionary<string, EntityResource> m_resources = new(StringComparer.Ordinal);

        private static readonly Dictionary<string, YamlMappingNode> m_entityOverrides = new(StringComparer.Ordinal);

        private static YamlResourceDisplay m_display;

        private static string m_overrideSource;

        public static void Load(string content, string source) {
            BeginLoad(source);
            LoadFile(content, source);
            FinishLoad();
        }

        public static void BeginLoad(string source) {
            m_resources.Clear();
            m_entityOverrides.Clear();
            m_display = null;
            m_overrideSource = source;
        }

        public static void LoadFile(string content, string source) {
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1
                || document.Documents[0].RootNode is not YamlMappingNode root
                || !TryGet(root, "Creatures", out YamlNode creaturesNode)
                || creaturesNode is not YamlMappingNode creatures) {
                throw new InvalidDataException($"Entity resource '{source}' must contain a Creatures mapping.");
            }

            LoadEntries(creatures, source);
        }

        internal static void LoadEntries(YamlMappingNode creatures, string source) {
            foreach ((YamlNode nameNode, YamlNode definitionNode) in creatures.Children) {
                string name = Scalar(nameNode, source);
                if (definitionNode is not YamlMappingNode definition) {
                    throw new InvalidDataException($"Entity '{name}' in '{source}' must contain a mapping.");
                }
                EntityResource resource = ParseEntity(name, definition, source);
                if (!m_resources.TryAdd(name, resource)) {
                    throw new InvalidDataException($"Entity resource '{name}' is defined more than once in '{source}'.");
                }
                if (TryGet(definition, "Components", out YamlNode componentsNode)
                    && componentsNode is YamlMappingNode) {
                    m_entityOverrides.Add(name, definition);
                }
            }
        }

        public static void FinishLoad() {
            foreach (string name in m_resources.Keys.ToArray()) {
                ResolveResource(name, []);
            }
        }

        internal static void LoadDisplay(string content, string source) => m_display = new YamlResourceDisplay(content, source);

        public static bool TryGetDisplay(string entityTemplateName, out string category, out int order) {
            if (m_display != null && m_display.TryGet(entityTemplateName, out YamlResourceDisplay.Entry entry)) {
                category = entry.Category;
                order = entry.Position;
                return true;
            }
            category = null;
            order = 0;
            return false;
        }

        public static bool TryGetLoot(string entityTemplateName, bool onFire, out List<ComponentLoot.Loot> loot) {
            loot = [];
            if (!m_resources.TryGetValue(entityTemplateName, out EntityResource resource)
                || !(onFire ? resource.LootOnFireDefined : resource.LootDefined)) {
                return false;
            }

            foreach (LootEntry entry in onFire ? resource.LootOnFire : resource.Loot) {
                int blockIndex = BlocksManager.GetBlockIndexById(entry.BlockId, true);
                loot.Add(
                    new ComponentLoot.Loot {
                        Value = Terrain.MakeBlockValue(blockIndex, 0, entry.Data),
                        MinCount = entry.MinCount,
                        MaxCount = entry.MaxCount,
                        Probability = entry.Probability
                    }
                );
            }
            loot.Sort((left, right) => left.Value - right.Value);
            return true;
        }

        public static bool TryGetFoodFactors(string entityTemplateName, out Dictionary<string, float> foodFactors) {
            if (m_resources.TryGetValue(entityTemplateName, out EntityResource resource)
                && resource.FoodFactorsDefined) {
                foodFactors = new Dictionary<string, float>(resource.FoodFactors, StringComparer.Ordinal);
                return true;
            }
            foodFactors = null;
            return false;
        }

        public static void ApplyOverrides(ValuesDictionary entityValuesDictionary) {
            string entityName = entityValuesDictionary.DatabaseObject?.Name;
            if (string.IsNullOrEmpty(entityName)) {
                return;
            }

            ApplyInheritedOverrides(entityValuesDictionary, entityValuesDictionary.DatabaseObject?.EffectiveInheritanceParent);
            if (m_entityOverrides.TryGetValue(entityName, out YamlMappingNode definition)) {
                ApplyEntityDefinition(entityValuesDictionary, entityName, definition, false);
            }
        }

        private static void ApplyInheritedOverrides(ValuesDictionary entityValuesDictionary, DatabaseObject parent) {
            if (parent == null || parent.Type.Name != "EntityTemplate") {
                return;
            }
            ApplyInheritedOverrides(entityValuesDictionary, parent.EffectiveInheritanceParent);
            if (m_entityOverrides.TryGetValue(parent.Name, out YamlMappingNode definition)) {
                ApplyEntityDefinition(entityValuesDictionary, parent.Name, definition, true);
            }
        }

        private static void ApplyEntityDefinition(
            ValuesDictionary entityValuesDictionary,
            string entityName,
            YamlMappingNode definition,
            bool inherited) {
            if (!TryGet(definition, "Components", out YamlNode componentsNode)
                || componentsNode is not YamlMappingNode components) {
                throw new InvalidDataException($"Entity '{entityName}' in '{m_overrideSource}' must contain a Components mapping.");
            }
            foreach ((YamlNode componentNameNode, YamlNode componentNode) in components.Children) {
                string componentName = Scalar(componentNameNode, m_overrideSource);
                if (componentNode is YamlScalarNode) {
                    continue;
                }
                if (componentNode is not YamlMappingNode componentFields) {
                    throw new InvalidDataException(
                        $"Entity '{entityName}' component '{componentName}' in '{m_overrideSource}' must contain a mapping."
                    );
                }
                ValuesDictionary componentValues = entityValuesDictionary.GetValue<ValuesDictionary>(componentName, null);
                if (componentValues == null) {
                    throw new InvalidDataException(
                        $"Entity '{entityName}' component '{componentName}' from '{m_overrideSource}' is not present in the database template."
                    );
                }
                if (inherited
                    && HasExplicitComponent(entityValuesDictionary.DatabaseObject, componentName)
                    && componentValues.DatabaseObject?.ExplicitInheritanceParent != null) {
                    continue;
                }
                ApplyMapping(componentValues, componentFields, $"{entityName}.{componentName}", skipTemplateReference: true);
            }
        }

        private static bool HasExplicitComponent(DatabaseObject entityDatabaseObject, string componentName) {
            return entityDatabaseObject?.GetExplicitNestingChildren(null, true).Any(
                child => child.Type.Name == "MemberComponentTemplate" && child.Name == componentName
            ) ?? false;
        }

        private static EntityResource ParseEntity(string name, YamlMappingNode definition, string source) {
            EntityResource result = new();
            foreach ((YamlNode fieldNode, YamlNode valueNode) in definition.Children) {
                string field = Scalar(fieldNode, source);
                switch (field) {
                    case "Inherit":
                        result.Inherit = Scalar(valueNode, source);
                        break;
                    case "Folder":
                    case "Description":
                    case "Mounts":
                    case "Parameters":
                        break;
                    case "Loot":
                        result.Loot = ParseLoot(valueNode, name, field, source);
                        result.LootDefined = true;
                        break;
                    case "LootOnFire":
                        result.LootOnFire = ParseLoot(valueNode, name, field, source);
                        result.LootOnFireDefined = true;
                        break;
                    case "FoodFactors":
                        result.FoodFactors = ParseFoodFactors(valueNode, name, source);
                        result.FoodFactorsDefined = true;
                        break;
                    case "Components":
                        if (valueNode is not YamlMappingNode) {
                            throw new InvalidDataException($"Entity '{name}' field 'Components' in '{source}' must be a mapping.");
                        }
                        break;
                    default:
                        throw new InvalidDataException($"Entity '{name}' in '{source}' has unknown field '{field}'.");
                }
            }
            return result;
        }

        private static EntityResource ResolveResource(string name, HashSet<string> path) {
            if (!m_resources.TryGetValue(name, out EntityResource resource)) {
                throw new InvalidDataException($"Entity resource '{name}' is referenced but not defined.");
            }
            if (string.IsNullOrEmpty(resource.Inherit)) {
                return resource;
            }
            if (!path.Add(name)) {
                throw new InvalidDataException($"Entity resource inheritance contains a cycle at '{name}'.");
            }
            EntityResource parent = ResolveResource(resource.Inherit, path);
            if (!resource.LootDefined && parent.LootDefined) {
                resource.Loot = [.. parent.Loot];
                resource.LootDefined = true;
            }
            if (!resource.LootOnFireDefined && parent.LootOnFireDefined) {
                resource.LootOnFire = [.. parent.LootOnFire];
                resource.LootOnFireDefined = true;
            }
            if (!resource.FoodFactorsDefined && parent.FoodFactorsDefined) {
                resource.FoodFactors = new Dictionary<string, float>(parent.FoodFactors, StringComparer.Ordinal);
                resource.FoodFactorsDefined = true;
            }
            path.Remove(name);
            return resource;
        }

        private static List<LootEntry> ParseLoot(YamlNode node, string entityName, string field, string source) {
            if (node is not YamlSequenceNode sequence) {
                throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' must be a sequence.");
            }
            List<LootEntry> result = [];
            foreach (YamlNode itemNode in sequence.Children) {
                if (itemNode is not YamlMappingNode item) {
                    throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' contains a non-mapping item.");
                }
                LootEntry entry = new() {
                    BlockId = RequiredScalar(item, "Block", entityName, field, source),
                    MinCount = OptionalInt(item, "MinCount", 1, entityName, field, source),
                    MaxCount = OptionalInt(item, "MaxCount", 1, entityName, field, source),
                    Probability = OptionalFloat(item, "Probability", 1f, entityName, field, source),
                    Data = OptionalInt(item, "Data", 0, entityName, field, source)
                };
                if (entry.MinCount < 0 || entry.MaxCount < entry.MinCount || entry.Probability < 0f || entry.Probability > 1f) {
                    throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' contains an invalid loot range.");
                }
                result.Add(entry);
            }
            return result;
        }

        private static Dictionary<string, float> ParseFoodFactors(YamlNode node, string entityName, string source) {
            if (node is not YamlMappingNode mapping) {
                throw new InvalidDataException($"Entity '{entityName}' field 'FoodFactors' in '{source}' must be a mapping.");
            }
            Dictionary<string, float> result = new(StringComparer.Ordinal);
            foreach ((YamlNode foodTypeNode, YamlNode valueNode) in mapping.Children) {
                string foodType = Scalar(foodTypeNode, source);
                if (!Enum.TryParse<FoodType>(foodType, false, out _)) {
                    throw new InvalidDataException($"Entity '{entityName}' contains unknown food type '{foodType}'.");
                }
                float value = ParseFloat(valueNode, entityName, "FoodFactors", source);
                result[foodType] = value;
            }
            return result;
        }

        private static int OptionalInt(YamlMappingNode mapping, string name, int defaultValue, string entityName, string field, string source) {
            return TryGet(mapping, name, out YamlNode node)
                ? ParseInt(node, entityName, field, source)
                : defaultValue;
        }

        private static float OptionalFloat(YamlMappingNode mapping, string name, float defaultValue, string entityName, string field, string source) {
            return TryGet(mapping, name, out YamlNode node)
                ? ParseFloat(node, entityName, field, source)
                : defaultValue;
        }

        private static string RequiredScalar(YamlMappingNode mapping, string name, string entityName, string field, string source) {
            if (!TryGet(mapping, name, out YamlNode node)) {
                throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' requires '{name}'.");
            }
            return Scalar(node, source);
        }

        private static int ParseInt(YamlNode node, string entityName, string field, string source) {
            if (!int.TryParse(Scalar(node, source), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)) {
                throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' contains an invalid integer.");
            }
            return value;
        }

        private static float ParseFloat(YamlNode node, string entityName, string field, string source) {
            if (!float.TryParse(Scalar(node, source), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)) {
                throw new InvalidDataException($"Entity '{entityName}' field '{field}' in '{source}' contains an invalid number.");
            }
            return value;
        }

        private static bool TryGet(YamlMappingNode mapping, string name, out YamlNode value) =>
            mapping.Children.TryGetValue(new YamlScalarNode(name), out value);

        private static void ApplyMapping(ValuesDictionary values, YamlMappingNode mapping, string path, bool skipTemplateReference = false) {
            foreach ((YamlNode keyNode, YamlNode valueNode) in mapping.Children) {
                string key = Scalar(keyNode, m_overrideSource);
                if (skipTemplateReference && key == "Use") {
                    continue;
                }
                if (valueNode is YamlMappingNode nestedMapping) {
                    ValuesDictionary nestedValues = values.GetValue<ValuesDictionary>(key, null);
                    if (nestedValues == null) {
                        nestedValues = new ValuesDictionary();
                        values.SetValue(key, nestedValues);
                    }
                    ApplyMapping(nestedValues, nestedMapping, $"{path}.{key}");
                    continue;
                }

                object existingValue = values.GetValue<object>(key, null);
                string value = GetYamlValue(valueNode, path, key);
                values.SetValue(key, ConvertValue(value, existingValue, path, key));
            }
        }

        private static string GetYamlValue(YamlNode node, string path, string key) {
            if (node is YamlScalarNode { Value: string scalar }) {
                return scalar;
            }
            if (node is YamlSequenceNode sequence) {
                return string.Join(",", sequence.Children.Select(child => Scalar(child, m_overrideSource)));
            }
            throw new InvalidDataException($"Entity override field '{path}.{key}' in '{m_overrideSource}' must be scalar or sequence.");
        }

        private static object ConvertValue(string value, object existingValue, string path, string key) {
            if (existingValue != null) {
                try {
                    return HumanReadableConverter.ConvertFromString(existingValue.GetType(), value);
                }
                catch (Exception exception) {
                    throw new InvalidDataException(
                        $"Entity override field '{path}.{key}' in '{m_overrideSource}' cannot be converted to {existingValue.GetType().Name}.",
                        exception
                    );
                }
            }
            if (bool.TryParse(value, out bool boolean)) {
                return boolean;
            }
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer)) {
                return integer;
            }
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)) {
                return number;
            }
            return value;
        }

        private static string Scalar(YamlNode node, string source) {
            if (node is YamlScalarNode { Value: string value }) {
                return value;
            }
            throw new InvalidDataException($"Entity resource '{source}' contains a non-scalar value where a scalar was expected.");
        }
    }
}
