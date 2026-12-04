using System.Globalization;
using System.Xml.Linq;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class YamlClothingData {
        const string DisplayFile = "000-Display.yml";
        const string BaseFile = "010-Base.yml";

        static readonly Dictionary<string, string> Defaults = new(StringComparer.Ordinal) {
            ["ArmorProtection"] = "0",
            ["Insulation"] = "0",
            ["MovementSpeedFactor"] = "1",
            ["SteedMovementSpeedFactor"] = "1",
            ["DensityModifier"] = "0",
            ["IsOuter"] = "False",
            ["CanBeDyed"] = "False",
            ["Layer"] = "1",
            ["PlayerLevelRequired"] = "1",
            ["ImpactSoundsFolder"] = ""
        };

        public static XElement Load(IReadOnlyDictionary<string, string> files, out Dictionary<string, int> resourceIndices) {
            if (!files.TryGetValue(DisplayFile, out string displayContent) || !files.TryGetValue(BaseFile, out string baseContent)) {
                throw new InvalidDataException($"Clothes: expected '{DisplayFile}' and '{BaseFile}'.");
            }
            YamlResourceDisplay display = new(displayContent, $"Clothes/{DisplayFile}");
            string baseLocation = $"Clothes/{BaseFile}";
            YamlMappingNode baseFile = ReadDocument(baseContent, baseLocation);
            if (baseFile.Children.Count != 1 || !baseFile.Children.TryGetValue(new YamlScalarNode("Profiles"), out YamlNode profilesNode)) {
                throw new InvalidDataException($"{baseLocation}: expected a Profiles mapping.");
            }
            Dictionary<string, Dictionary<string, string>> profiles = new(StringComparer.Ordinal);
            foreach ((YamlNode nameNode, YamlNode fields) in Mapping(profilesNode, baseLocation).Children) {
                string name = NonEmpty(nameNode, baseLocation);
                profiles.Add(name, ReadFields(fields, $"{baseLocation}/Profiles/{name}", true));
            }

            resourceIndices = new(StringComparer.Ordinal);
            HashSet<string> indexes = new(StringComparer.Ordinal);
            List<(int Position, XElement Element)> entries = [];
            foreach ((string file, string content) in files) {
                if (file is DisplayFile or BaseFile) {
                    continue;
                }
                string source = $"Clothes/{file}";
                foreach ((YamlNode idNode, YamlNode entryNode) in ReadDocument(content, source).Children) {
                    string id = NonEmpty(idNode, source);
                    string location = $"{source}/{id}";
                    if (!display.TryGet(id, out YamlResourceDisplay.Entry displayEntry)) {
                        throw new InvalidDataException($"{location}: missing from '{DisplayFile}'.");
                    }
                    Dictionary<string, string> fields = ReadFields(entryNode, location, false);
                    string index = Require(fields, "Index", location);
                    if (!resourceIndices.TryAdd(id, int.Parse(index, CultureInfo.InvariantCulture))) {
                        throw new InvalidDataException($"{location}: duplicate clothing ID '{id}'.");
                    }
                    if (!indexes.Add(index)) {
                        throw new InvalidDataException($"{location}: duplicate clothing Index {index}.");
                    }
                    Dictionary<string, string> attributes = new(Defaults, StringComparer.Ordinal);
                    attributes["Class"] = typeof(ClothingData).FullName;
                    attributes["DisplayName"] = $"[ClothingBlock:{index}]";
                    attributes["Description"] = $"[ClothingBlock:{index}]";
                    if (fields.Remove("Inherit", out string profile)) {
                        if (!profiles.TryGetValue(profile, out Dictionary<string, string> inherited)) {
                            throw new InvalidDataException($"{location}/Inherit: unknown profile '{profile}'.");
                        }
                        foreach ((string key, string value) in inherited) {
                            attributes[key] = value;
                        }
                    }
                    foreach ((string key, string value) in fields) {
                        attributes[key] = value;
                    }
                    string slot = Require(attributes, "Slot", location);
                    if (!ClothingSlot.ClothingSlots.ContainsKey(slot)) {
                        throw new InvalidDataException($"{location}/Slot: unknown clothing slot '{slot}'.");
                    }
                    Require(attributes, "Sturdiness", location);
                    Require(attributes, "TextureName", location);
                    XElement element = new("ClothingData", attributes.Select(field => new XAttribute(field.Key, field.Value)));
                    entries.Add((displayEntry.Position, element));
                }
            }
            if (entries.Count == 0 || entries.Count != display.Count) {
                throw new InvalidDataException($"Clothes/{DisplayFile}: expected each defined clothing ID exactly once.");
            }
            // The mod API applies its overrides to a fresh XML tree on every initialization.
            return new XElement("Clothes", entries.OrderBy(entry => entry.Position).Select(entry => entry.Element));
        }

        static Dictionary<string, string> ReadFields(YamlNode node, string location, bool isProfile) {
            Dictionary<string, string> fields = new(StringComparer.Ordinal);
            foreach ((YamlNode keyNode, YamlNode valueNode) in Mapping(node, location).Children) {
                string key = NonEmpty(keyNode, location);
                string fieldLocation = $"{location}/{key}";
                fields.Add(key, key switch {
                    "Index" when !isProfile => ReadInteger(valueNode, fieldLocation, 0, 1023),
                    "Inherit" when !isProfile => NonEmpty(valueNode, fieldLocation),
                    "Slot" or "TextureName" => NonEmpty(valueNode, fieldLocation),
                    "DisplayName" or "Description" or "ImpactSoundsFolder" => Scalar(valueNode, fieldLocation),
                    "IsOuter" or "CanBeDyed" or "UseLazyLoading" => ReadBoolean(valueNode, fieldLocation),
                    "Layer" => ReadInteger(valueNode, fieldLocation, 0, int.MaxValue),
                    "PlayerLevelRequired" => ReadInteger(valueNode, fieldLocation, 1, int.MaxValue),
                    "ArmorProtection" or "Insulation" => ReadNumber(valueNode, fieldLocation, 0, true),
                    "Sturdiness" or "MovementSpeedFactor" or "SteedMovementSpeedFactor" => ReadNumber(valueNode, fieldLocation, 0, false),
                    "DensityModifier" => ReadNumber(valueNode, fieldLocation, float.NegativeInfinity, false),
                    _ => throw new InvalidDataException($"{fieldLocation}: unknown clothing field.")
                });
            }
            return fields;
        }

        static string Require(Dictionary<string, string> fields, string key, string location) =>
            fields.TryGetValue(key, out string value) ? value : throw new InvalidDataException($"{location}: missing field '{key}'.");

        static YamlMappingNode ReadDocument(string content, string location) {
            YamlStream stream = new();
            try {
                stream.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{location}: invalid clothing YAML.", error);
            }
            return stream.Documents.Count == 1
                ? Mapping(stream.Documents[0].RootNode, location)
                : throw new InvalidDataException($"{location}: expected one YAML document.");
        }

        static YamlMappingNode Mapping(YamlNode node, string location) =>
            node as YamlMappingNode ?? throw new InvalidDataException($"{location}: expected a mapping.");

        static string Scalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value } ? value
                : throw new InvalidDataException($"{location}: expected a scalar.");

        static string NonEmpty(YamlNode node, string location) {
            string value = Scalar(node, location);
            return !string.IsNullOrWhiteSpace(value) ? value
                : throw new InvalidDataException($"{location}: expected a non-empty value.");
        }

        static string ReadBoolean(YamlNode node, string location) =>
            bool.TryParse(Scalar(node, location), out bool value) ? value.ToString()
                : throw new InvalidDataException($"{location}: expected true or false.");

        static string ReadInteger(YamlNode node, string location, int min, int max) =>
            int.TryParse(Scalar(node, location), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value >= min && value <= max
                ? value.ToString(CultureInfo.InvariantCulture)
                : throw new InvalidDataException($"{location}: expected an integer between {min} and {max}.");

        static string ReadNumber(YamlNode node, string location, float min, bool inclusive) {
            string number = Scalar(node, location);
            if (!float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                || !float.IsFinite(value)
                || (inclusive ? value < min : value <= min)) {
                throw new InvalidDataException($"{location}: '{number}' is outside the supported numeric range.");
            }
            return number;
        }
    }
}
