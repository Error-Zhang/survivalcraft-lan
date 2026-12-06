using System.Globalization;
using TemplatesDatabase;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class PlayerStartLoadouts {
        const string Asset = "Worlds/040-Loadouts";
        static readonly string[] ClothingSlots = ["Feet", "Legs", "Torso", "Head"];

        sealed record Outfit(string BuiltInSkinContains, Dictionary<string, string> Clothes);
        sealed record OutfitSet(Outfit Default, List<Outfit> Variants);
        sealed record Item(int Contents, int Count, HashSet<GameMode> GameModes);

        readonly Dictionary<PlayerClass, OutfitSet> m_outfits = [];
        readonly Dictionary<int, Item> m_inventory = [];

        public static PlayerStartLoadouts Load(GameRuntimeServices runtime) {
            BlockRegistrySnapshot registry = runtime.BlockRegistry;
            int clothingBlockId = registry.BuiltIn.Clothing;
            var clothing = (ClothingBlock)registry.Blocks[clothingBlockId];
            return new PlayerStartLoadouts(runtime.GetContent<string>(Asset, ".yml"), clothingBlockId, clothing.ResourceIndices,
                id => registry.GetBlockIndexById(id));
        }

        internal PlayerStartLoadouts(string content, int clothingBlockId, IReadOnlyDictionary<string, int> clothing, Func<string, int> resolveBlock) {
            YamlStream yaml = new();
            try {
                yaml.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{Asset}.yml: invalid YAML.", error);
            }
            if (yaml.Documents.Count != 1) {
                throw new InvalidDataException($"{Asset}.yml: expected one YAML document.");
            }
            Dictionary<string, YamlNode> root = ReadMapping(yaml.Documents[0].RootNode, "");
            if (root.Count != 2 || !root.TryGetValue("Outfits", out YamlNode outfits) || !root.TryGetValue("Inventory", out YamlNode inventory)) {
                throw new InvalidDataException($"{Asset}.yml: expected Outfits and Inventory.");
            }
            foreach ((string name, YamlNode node) in ReadMapping(outfits, "/Outfits")) {
                string path = $"/Outfits/{name}";
                PlayerClass playerClass = ReadEnum<PlayerClass>(name, path);
                Outfit fallback = null;
                List<Outfit> variants = [];
                foreach ((string id, YamlNode definition) in ReadMapping(node, path)) {
                    string location = $"{path}/{id}";
                    Dictionary<string, YamlNode> fields = ReadMapping(definition, location);
                    fields.Remove("BuiltInSkinContains", out YamlNode selector);
                    if ((id == "Default") != (selector == null)) {
                        throw Invalid(location, "Only variants require BuiltInSkinContains.");
                    }
                    Dictionary<string, string> clothes = new(StringComparer.Ordinal);
                    foreach ((string slot, YamlNode items) in fields) {
                        if (!ClothingSlots.Contains(slot)) {
                            throw Invalid($"{location}/{slot}", "Unknown clothing slot.");
                        }
                        List<string> values = [];
                        foreach ((string clothingId, YamlNode colorNode) in ReadMapping(items, $"{location}/{slot}")) {
                            string itemLocation = $"{location}/{slot}/{clothingId}";
                            if (!clothing.TryGetValue(clothingId, out int index)) {
                                throw Invalid(itemLocation, "Unknown clothing ID.");
                            }
                            string color = Scalar(colorNode, itemLocation);
                            values.Add(PlayerData.MakeClothingValue(clothingBlockId, index, color == "_" ? 0 : ReadInt(color, 0, 15, itemLocation)));
                        }
                        clothes.Add(slot, string.Join(';', values));
                    }
                    Outfit outfit = new(selector == null ? null : Scalar(selector, $"{location}/BuiltInSkinContains"), clothes);
                    if (id == "Default") {
                        fallback = outfit;
                    }
                    else {
                        variants.Add(outfit);
                    }
                }
                m_outfits.Add(playerClass, new OutfitSet(fallback ?? throw Invalid(path, "Missing Default outfit."), variants));
            }
            if (m_outfits.Count != Enum.GetValues<PlayerClass>().Length) {
                throw Invalid("/Outfits", "Expected a Default outfit for every player class.");
            }

            foreach ((string slot, YamlNode node) in ReadMapping(inventory, "/Inventory")) {
                string path = $"/Inventory/{slot}";
                int index = ReadInt(slot, 0, int.MaxValue, path);
                Dictionary<string, YamlNode> fields = ReadMapping(node, path);
                if (!fields.Remove("Block", out YamlNode blockNode)) {
                    throw Invalid(path, "Missing Block.");
                }
                string blockId = Scalar(blockNode, $"{path}/Block");
                int contents = resolveBlock(blockId);
                if (contents <= 0) {
                    throw Invalid($"{path}/Block", $"Unknown item block '{blockId}'.");
                }
                int count = fields.Remove("Count", out YamlNode countNode)
                    ? ReadInt(Scalar(countNode, $"{path}/Count"), 1, int.MaxValue, $"{path}/Count") : 1;
                HashSet<GameMode> gameModes = fields.Remove("GameModes", out YamlNode modesNode)
                    ? ReadModes(modesNode, $"{path}/GameModes") : null;
                if (fields.Count > 0) {
                    throw Invalid(path, $"Unknown field '{fields.Keys.First()}'.");
                }
                if (!m_inventory.TryAdd(index, new Item(contents, count, gameModes))) {
                    throw Invalid(path, "Duplicate slot number.");
                }
            }
        }

        public ValuesDictionary CreateClothes(PlayerClass playerClass, string skinName, bool respawn) {
            Outfit outfit = null;
            if (!respawn) {
                OutfitSet set = m_outfits[playerClass == PlayerClass.Female ? PlayerClass.Female : PlayerClass.Male];
                outfit = set.Default;
                if (!string.IsNullOrEmpty(skinName) && CharacterSkinsManager.IsBuiltIn(skinName)) {
                    outfit = set.Variants.Find(candidate => skinName.Contains(candidate.BuiltInSkinContains, StringComparison.Ordinal)) ?? outfit;
                }
            }
            ValuesDictionary values = new();
            foreach (string slot in ClothingSlots) {
                values.Add(slot, outfit?.Clothes.GetValueOrDefault(slot) ?? string.Empty);
            }
            return values;
        }

        public ValuesDictionary CreateInventory(GameMode mode, bool respawn) {
            ValuesDictionary slots = new();
            foreach ((int index, Item item) in m_inventory) {
                int count = !respawn && (item.GameModes == null || item.GameModes.Contains(mode)) ? item.Count : 0;
                slots.Add($"Slot{index.ToString(CultureInfo.InvariantCulture)}",
                    new ValuesDictionary { { "Contents", Terrain.MakeBlockValue(item.Contents) }, { "Count", count } });
            }
            return slots;
        }

        static Dictionary<string, YamlNode> ReadMapping(YamlNode node, string path) =>
            node is YamlMappingNode mapping
                ? mapping.Children.ToDictionary(pair => Scalar(pair.Key, path), pair => pair.Value, StringComparer.Ordinal)
                : throw Invalid(path, "Expected a mapping.");

        static HashSet<GameMode> ReadModes(YamlNode node, string path) =>
            node is YamlSequenceNode sequence
                ? sequence.Children.Select(mode => ReadEnum<GameMode>(Scalar(mode, path), path)).ToHashSet()
                : throw Invalid(path, "Expected a list of game modes.");

        static string Scalar(YamlNode node, string path) =>
            node is YamlScalarNode { Value: string value } && !string.IsNullOrWhiteSpace(value)
                ? value : throw Invalid(path, "Expected a non-empty scalar.");

        static int ReadInt(string text, int min, int max, string path) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) && min <= value && value <= max
                ? value : throw Invalid(path, $"Expected an integer from {min} to {max}.");

        static T ReadEnum<T>(string name, string path) where T : struct, Enum =>
            Enum.TryParse(name, out T value) && Enum.GetName(value) == name
                ? value : throw Invalid(path, $"Unknown {typeof(T).Name} '{name}'.");

        static InvalidDataException Invalid(string path, string message) => new($"{Asset}.yml{path}: {message}");
    }
}
