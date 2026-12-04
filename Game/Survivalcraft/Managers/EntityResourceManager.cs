using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace Game {
    public static class EntityResourceManager {
        private sealed class EntityResource {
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

        public static void Load(string content, string source) {
            YamlStream document = new();
            document.Load(new StringReader(content));
            if (document.Documents.Count != 1
                || document.Documents[0].RootNode is not YamlMappingNode root
                || !TryGet(root, "Creatures", out YamlNode creaturesNode)
                || creaturesNode is not YamlMappingNode creatures) {
                throw new InvalidDataException($"Entity resource '{source}' must contain a Creatures mapping.");
            }

            m_resources.Clear();
            foreach ((YamlNode nameNode, YamlNode definitionNode) in creatures.Children) {
                string name = Scalar(nameNode, source);
                if (definitionNode is not YamlMappingNode definition) {
                    throw new InvalidDataException($"Entity '{name}' in '{source}' must contain a mapping.");
                }
                if (!m_resources.TryAdd(name, ParseEntity(name, definition, source))) {
                    throw new InvalidDataException($"Entity resource '{name}' is defined more than once in '{source}'.");
                }
            }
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

        private static EntityResource ParseEntity(string name, YamlMappingNode definition, string source) {
            EntityResource result = new();
            foreach ((YamlNode fieldNode, YamlNode valueNode) in definition.Children) {
                string field = Scalar(fieldNode, source);
                switch (field) {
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
                    default:
                        throw new InvalidDataException($"Entity '{name}' in '{source}' has unknown field '{field}'.");
                }
            }
            return result;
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

        private static string Scalar(YamlNode node, string source) {
            if (node is YamlScalarNode { Value: string value }) {
                return value;
            }
            throw new InvalidDataException($"Entity resource '{source}' contains a non-scalar value where a scalar was expected.");
        }
    }
}
