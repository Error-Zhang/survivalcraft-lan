using System.Globalization;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlCraftingRecipes {
        private static readonly Regex m_recipeId = new(@"\A[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private readonly Dictionary<string, string> m_recipeSources = new(StringComparer.Ordinal);
        private readonly List<(Block ResultBlock, YamlNode Node, string Location)> m_definitions = [];

        public void Add(string blockId, Block block, YamlNode definitions, string source) {
            foreach ((string id, YamlNode recipeNode) in GetFields(definitions, source)) {
                string location = $"{source} ({blockId}, {id})";
                if (!m_recipeId.IsMatch(id)) {
                    throw new InvalidDataException($"{location}: expected a lowercase recipe ID with no namespace.");
                }
                int separator = blockId.IndexOf(':');
                string resourceId = separator < 0 ? id : blockId[..(separator + 1)] + id;
                if (!m_recipeSources.TryAdd(resourceId, location)) {
                    throw new InvalidDataException($"Duplicate recipe ID '{resourceId}' in '{m_recipeSources[resourceId]}' and '{location}'.");
                }
                m_definitions.Add((block, recipeNode, location));
            }
        }

        public ResolvedRecipe[] Resolve(Func<string, int> indexOf, IReadOnlyList<Block> blocks) {
            Dictionary<string, bool> ingredientExists = new(StringComparer.Ordinal);
            return m_definitions.Select(definition =>
                    ReadRecipe(definition.ResultBlock, definition.Node, definition.Location, indexOf, HasIngredient))
                .OrderBy(item => item.Order ?? int.MaxValue)
                .Select(item => item.Recipe)
                .ToArray();

            bool HasIngredient(string id) {
                if (!ingredientExists.TryGetValue(id, out bool exists)) {
                    exists = blocks.Any(block => block.MatchCrafingId(id));
                    ingredientExists.Add(id, exists);
                }
                return exists;
            }
        }

        private static (int? Order, ResolvedRecipe Recipe) ReadRecipe(Block resultBlock, YamlNode node, string location,
            Func<string, int> indexOf, Func<string, bool> hasIngredient) {
            Dictionary<string, YamlNode> fields = GetFields(node, location);
            string resultData = TakeScalar(fields, "ResultData", location);
            int data = resultData == null ? 0 : ReadInteger(resultData, 0, 0x3FFFF, location, "ResultData");
            long resultValue = Terrain.MakeBlockValue(resultBlock.BlockIndex, 0, data);
            if (TakeScalar(fields, "ResultPaint", location) is string paint) {
                if (resultData != null || resultBlock is not CubeBlock { Painting: { } painting }) {
                    throw new InvalidDataException($"{location}: ResultPaint requires a cube with a paint state layout and cannot be combined with ResultData.");
                }
                resultValue = painting.Paint(null, resultValue, ReadInteger(paint, 0, 15, location, "ResultPaint"));
            }

            CraftingRecipe recipe = new() {
                ResultValue = resultValue,
                ResultCount = ReadInteger(TakeScalar(fields, "ResultCount", location) ?? "1", 1, int.MaxValue, location, "ResultCount"),
                RequiredHeatLevel = ReadNonNegativeFloat(TakeScalar(fields, "RequiredHeatLevel", location) ?? "0", location, "RequiredHeatLevel"),
                RequiredPlayerLevel = ReadNonNegativeFloat(TakeScalar(fields, "RequiredPlayerLevel", location) ?? "1", location, "RequiredPlayerLevel"),
                DisplayOrder = ReadInteger(TakeScalar(fields, "DisplayOrder", location) ?? "0", int.MinValue, int.MaxValue, location, "DisplayOrder"),
                Description = TakeScalar(fields, "Description", location) ?? "[0]",
                Message = TakeScalar(fields, "Message", location)
            };

            string remains = TakeScalar(fields, "Remains", location);
            string remainsCount = TakeScalar(fields, "RemainsCount", location);
            if (remains != null) {
                string id = remains;
                int remainsData = 0;
                int separator = remains.LastIndexOf(':');
                if (separator >= 0 && int.TryParse(remains.AsSpan(separator + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) {
                    id = remains[..separator];
                    remainsData = ReadInteger(remains[(separator + 1)..], 0, 0x3FFFF, location, "Remains");
                }
                int remainsIndex = indexOf(id);
                if (remainsIndex < 0) {
                    throw new InvalidDataException($"{location}: unknown Remains block ID '{id}'.");
                }
                recipe.RemainsValue = Terrain.MakeBlockValue(remainsIndex, 0, remainsData);
                recipe.RemainsCount = ReadInteger(remainsCount ?? "1", 1, int.MaxValue, location, "RemainsCount");
            }
            else if (remainsCount != null) {
                throw new InvalidDataException($"{location}: RemainsCount requires Remains.");
            }

            if (Take(fields, "Ingredients") is not YamlSequenceNode rows
                || rows.Children.Count is < 1 or > CraftingRecipe.MaxSize) {
                throw new InvalidDataException($"{location}: Ingredients must contain one to three rows.");
            }
            ReadIngredients(recipe, rows, location, hasIngredient);

            int? order = TakeScalar(fields, "Order", location) is string orderText
                ? ReadInteger(orderText, 0, int.MaxValue, location, "Order")
                : null;
            CheckUnusedFields(fields, location);
            return (order, new ResolvedRecipe(resultBlock, recipe));
        }

        internal sealed class ResolvedRecipe(Block resultBlock, CraftingRecipe definition) {
            public CraftingRecipe CreateLocalizedRecipe() {
                CraftingRecipe recipe = definition.Copy();
                string description = recipe.Description;
                if (description.StartsWith('[') && description.EndsWith(']')
                    && resultBlock.TryGetLocalizedText(Terrain.ExtractData(recipe.ResultValue),
                        $"CRDescription:{description[1..^1]}", out string localizedDescription)) {
                    recipe.Description = localizedDescription;
                }
                return recipe;
            }
        }

        private static void ReadIngredients(CraftingRecipe recipe, YamlSequenceNode rows, string location, Func<string, bool> hasIngredient) {
            for (int rowIndex = 0; rowIndex < rows.Children.Count; rowIndex++) {
                if (rows.Children[rowIndex] is not YamlSequenceNode row
                    || row.Children.Count is < 1 or > CraftingRecipe.MaxSize) {
                    throw new InvalidDataException($"{location}: each ingredient row must contain one to three slots.");
                }
                for (int column = 0; column < row.Children.Count; column++) {
                    if (row.Children[column] is not YamlScalarNode ingredient) {
                        throw new InvalidDataException($"{location}: an ingredient slot must contain a crafting ID or null.");
                    }
                    string value = ingredient.Value;
                    if (value == null || (ingredient.Style == ScalarStyle.Plain && value is "" or "~" or "null" or "Null" or "NULL")) {
                        continue;
                    }
                    CraftingRecipesManager.DecodeIngredient(value, out string craftingId, out int? data);
                    if (!hasIngredient(craftingId)) {
                        throw new InvalidDataException($"{location}: unknown crafting ID '{value}'.");
                    }
                    if (data is < 0 or > 0x3FFFF) {
                        throw new InvalidDataException($"{location}: ingredient data in '{value}' must be between 0 and 0x3FFFF.");
                    }
                    recipe.Ingredients[rowIndex * CraftingRecipe.MaxSize + column] = value;
                }
            }
            if (recipe.Ingredients.All(string.IsNullOrEmpty)) {
                throw new InvalidDataException($"{location}: a recipe needs at least one ingredient.");
            }
        }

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

        private static float ReadNonNegativeFloat(string value, string location, string field) {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || !float.IsFinite(number) || number < 0) {
                throw new InvalidDataException($"{location}: '{field}' must be a nonnegative number.");
            }
            return number;
        }

        private static void CheckUnusedFields(Dictionary<string, YamlNode> fields, string location) {
            if (fields.Count != 0) {
                throw new InvalidDataException($"{location}: unknown field '{fields.Keys.First()}'.");
            }
        }
    }
}
