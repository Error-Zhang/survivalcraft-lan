using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlCraftingRecipes {
        private static readonly Regex m_recipeId = new(@"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex m_legacyOrder = new(@"\A[0-9]{3}-(?<group>[A-Za-z_][A-Za-z0-9_]*)/[0-9]{3}\z", RegexOptions.CultureInvariant);
        private readonly Dictionary<string, string> m_recipeSources = new(StringComparer.Ordinal);
        private readonly HashSet<string> m_legacyOrders = new(StringComparer.Ordinal);
        private readonly List<(string Order, string Group, XElement Element)> m_recipes = [];

        public void Add(string blockClass, YamlNode definitions, string source) {
            foreach ((string id, YamlNode recipeNode) in GetFields(definitions, source)) {
                string location = $"{source} ({blockClass}, {id})";
                if (!m_recipeId.IsMatch(id)) {
                    throw new InvalidDataException($"{location}: expected a lowercase recipe ID with no namespace.");
                }
                if (!m_recipeSources.TryAdd(id, location)) {
                    throw new InvalidDataException($"Duplicate recipe ID '{id}' in '{m_recipeSources[id]}' and '{location}'.");
                }
                m_recipes.Add(ReadRecipe(blockClass, recipeNode, location));
            }
        }

        public XElement CreateXml() {
            XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
            XElement root = new("Recipes",
                new XAttribute(XNamespace.Xmlns + "xsi", xsi),
                new XAttribute(xsi + "noNamespaceSchemaLocation", "CraftingRecipes.xsd"));

            XElement group = null;
            foreach (var recipe in m_recipes.OrderBy(item => item.Order == null).ThenBy(item => item.Order, StringComparer.Ordinal)) {
                if (recipe.Group == null) {
                    root.Add(recipe.Element);
                    continue;
                }

                if (group?.Name.LocalName != recipe.Group) {
                    group = new XElement(recipe.Group);
                    root.Add(group);
                }
                group.Add(recipe.Element);
            }
            return root;
        }

        private (string Order, string Group, XElement Element) ReadRecipe(string blockClass, YamlNode node, string location) {
            Dictionary<string, YamlNode> fields = GetFields(node, location);

            string result = blockClass;
            if (TakeScalar(fields, "ResultData", location) is string data) {
                ReadInteger(data, 0, 0x3FFFF, location, "ResultData");
                result += ":" + data;
            }

            string count = TakeScalar(fields, "ResultCount", location) ?? "1";
            ReadInteger(count, 1, int.MaxValue, location, "ResultCount");
            string heat = TakeScalar(fields, "RequiredHeatLevel", location) ?? "0";
            ReadNonNegativeFloat(heat, location, "RequiredHeatLevel");
            XElement recipe = new("Recipe",
                new XAttribute("Result", result),
                new XAttribute("ResultCount", count),
                new XAttribute("RequiredHeatLevel", heat),
                new XAttribute("Description", TakeScalar(fields, "Description", location) ?? "[0]"));

            if (TakeScalar(fields, "RequiredPlayerLevel", location) is string playerLevel) {
                ReadNonNegativeFloat(playerLevel, location, "RequiredPlayerLevel");
                recipe.SetAttributeValue("RequiredPlayerLevel", playerLevel);
            }
            if (TakeScalar(fields, "DisplayOrder", location) is string displayOrder) {
                ReadInteger(displayOrder, int.MinValue, int.MaxValue, location, "DisplayOrder");
                recipe.SetAttributeValue("DisplayOrder", displayOrder);
            }
            recipe.SetAttributeValue("Message", TakeScalar(fields, "Message", location));

            string remains = TakeScalar(fields, "Remains", location);
            string remainsCount = TakeScalar(fields, "RemainsCount", location);
            if (remains != null) {
                remainsCount ??= "1";
                ReadInteger(remainsCount, 1, int.MaxValue, location, "RemainsCount");
                recipe.SetAttributeValue("Remains", remains);
                recipe.SetAttributeValue("RemainsCount", remainsCount);
            }
            else if (remainsCount != null) {
                throw new InvalidDataException($"{location}: RemainsCount requires Remains.");
            }

            if (Take(fields, "Ingredients") is not YamlSequenceNode rows
                || rows.Children.Count is < 1 or > CraftingRecipe.MaxSize) {
                throw new InvalidDataException($"{location}: Ingredients must contain one to three rows.");
            }

            YamlNode legacyNode = Take(fields, "Legacy");
            Dictionary<string, YamlNode> legacy = legacyNode == null ? new() : GetFields(legacyNode, location);
            string order = TakeScalar(legacy, "Order", location);
            string group = null;
            if (order != null) {
                Match match = m_legacyOrder.Match(order);
                if (!match.Success || !m_legacyOrders.Add(order)) {
                    throw new InvalidDataException($"{location}: invalid or duplicate legacy order '{order}'.");
                }
                group = match.Groups["group"].Value;
            }

            string symbols = TakeScalar(legacy, "Symbols", location);
            if (symbols != null && (symbols.Any(c => !IsSymbol(c)) || symbols.Distinct().Count() != symbols.Length)) {
                throw new InvalidDataException($"{location}: Legacy.Symbols must contain distinct lowercase letters.");
            }
            YamlNode unused = Take(legacy, "UnusedIngredients");
            YamlNode padding = Take(legacy, "TrailingSpaces");
            CheckUnusedFields(fields, location);
            CheckUnusedFields(legacy, location + " Legacy");

            WriteIngredients(recipe, rows, symbols, unused, padding, location);
            return (order, group, recipe);
        }

        private static void WriteIngredients(XElement recipe, YamlSequenceNode rows, string symbols, YamlNode unused, YamlNode padding, string location) {
            int[] trailingSpaces = new int[rows.Children.Count];
            if (padding != null) {
                if (padding is not YamlSequenceNode paddingRows || paddingRows.Children.Count != trailingSpaces.Length) {
                    throw new InvalidDataException($"{location}: Legacy.TrailingSpaces must match the number of ingredient rows.");
                }
                for (int i = 0; i < trailingSpaces.Length; i++) {
                    string value = ReadScalar(paddingRows.Children[i], location);
                    trailingSpaces[i] = ReadInteger(value, 0, int.MaxValue, location, "Legacy.TrailingSpaces");
                }
            }

            Dictionary<string, char> symbolByIngredient = new(StringComparer.Ordinal);
            StringBuilder pattern = new();
            for (int rowIndex = 0; rowIndex < rows.Children.Count; rowIndex++) {
                if (rows.Children[rowIndex] is not YamlSequenceNode row
                    || row.Children.Count is < 1 or > CraftingRecipe.MaxSize) {
                    throw new InvalidDataException($"{location}: each ingredient row must contain one to three slots.");
                }

                pattern.Append("\n      \"");
                foreach (YamlNode slot in row.Children) {
                    if (slot is not YamlScalarNode ingredient) {
                        throw new InvalidDataException($"{location}: an ingredient slot must contain a crafting ID or null.");
                    }

                    string value = ingredient.Value;
                    if (value == null || (ingredient.Style == ScalarStyle.Plain && value is "" or "~" or "null" or "Null" or "NULL")) {
                        pattern.Append(' ');
                        continue;
                    }

                    if (!symbolByIngredient.TryGetValue(value, out char symbol)) {
                        int index = symbolByIngredient.Count;
                        if (symbols != null && index >= symbols.Length) {
                            throw new InvalidDataException($"{location}: Legacy.Symbols must match the number of distinct ingredients.");
                        }
                        symbol = symbols == null ? (char)('a' + index) : symbols[index];
                        symbolByIngredient.Add(value, symbol);
                        recipe.Add(new XAttribute(symbol.ToString(), value));
                    }
                    pattern.Append(symbol);
                }
                pattern.Append(' ', trailingSpaces[rowIndex]).Append('"');
            }

            if (symbolByIngredient.Count == 0 || symbols != null && symbols.Length != symbolByIngredient.Count) {
                throw new InvalidDataException($"{location}: a recipe needs an ingredient in each configured symbol mapping.");
            }
            if (unused != null) {
                foreach ((string key, YamlNode value) in GetFields(unused, location)) {
                    if (key.Length != 1 || !IsSymbol(key[0]) || recipe.Attribute(key) != null) {
                        throw new InvalidDataException($"{location}: invalid or repeated unused legacy ingredient symbol '{key}'.");
                    }
                    recipe.Add(new XAttribute(key, ReadScalar(value, location)));
                }
            }

            recipe.Value = pattern.Append("\n    ").ToString();
        }

        private static bool IsSymbol(char value) => value is >= 'a' and <= 'z';

        private static Dictionary<string, YamlNode> GetFields(YamlNode node, string location) =>
            node is YamlMappingNode mapping
                ? mapping.Children.ToDictionary(pair => ReadScalar(pair.Key, location), pair => pair.Value, StringComparer.Ordinal)
                : throw new InvalidDataException($"{location}: expected a YAML mapping.");

        private static YamlNode Take(Dictionary<string, YamlNode> fields, string name) =>
            fields.Remove(name, out YamlNode value) ? value : null;

        private static string TakeScalar(Dictionary<string, YamlNode> fields, string name, string location) =>
            Take(fields, name) is YamlNode value ? ReadScalar(value, location) : null;

        private static string ReadScalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value }
                ? value
                : throw new InvalidDataException($"{location}: expected a scalar value at {node.Start}.");

        private static int ReadInteger(string value, int min, int max, string location, string field) =>
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && number >= min && number <= max
                ? number
                : throw new InvalidDataException($"{location}: '{field}' is outside the supported integer range.");

        private static void ReadNonNegativeFloat(string value, string location, string field) {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || !float.IsFinite(number) || number < 0) {
                throw new InvalidDataException($"{location}: '{field}' must be a nonnegative number.");
            }
        }

        private static void CheckUnusedFields(Dictionary<string, YamlNode> fields, string location) {
            if (fields.Count != 0) {
                throw new InvalidDataException($"{location}: unknown field '{fields.Keys.First()}'.");
            }
        }
    }
}
