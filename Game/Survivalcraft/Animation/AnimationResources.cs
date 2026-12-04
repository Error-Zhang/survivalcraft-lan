using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Engine.Animation;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game.Animation {
    internal static class AnimationResources {
        sealed record Definition(string Source, JsonObject Fields);

        static readonly JsonSerializerOptions s_templateOptions = new(AnimationTemplateManager.s_jsonOptions) {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        static readonly JsonSerializerOptions s_animationOptions = new(AnimationConfigLoader.s_jsonOptions) {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        static Dictionary<string, Definition> s_animations = new(StringComparer.Ordinal);

        public static void Load() {
            Dictionary<string, Definition> templates = new(StringComparer.Ordinal);
            Dictionary<string, Definition> animations = new(StringComparer.Ordinal);
            foreach (ContentInfo file in ContentManager.List("Animations").Where(file => file.ContentSuffix == ".yml")
                .OrderBy(file => file.AbsolutePath, StringComparer.Ordinal)) {
                string source = file.AbsolutePath;
                ReadFile(source, ContentManager.Get<string>(file.ContentPath, ".yml"), templates, animations);
            }

            Dictionary<string, AnimationTemplate> registered = new(StringComparer.Ordinal);
            foreach ((string id, Definition definition) in Resolve(templates)) {
                JsonObject fields = definition.Fields;
                AssignLayerIndices(fields, definition.Source);
                AnimationTemplateConfig template = Deserialize<AnimationTemplateConfig>(definition, s_templateOptions);
                template.Name = id;
                registered.Add(id, AnimationTemplateManager.CreateTemplateFromConfig(template));
            }
            Dictionary<string, Definition> resolvedAnimations = Resolve(animations);
            AnimationConfigLoader loader = new();
            foreach (Definition definition in resolvedAnimations.Values) {
                AssignLayerIndices(definition.Fields, definition.Source);
                AnimationConfig config = Deserialize<AnimationConfig>(definition, s_animationOptions);
                try {
                    loader.ValidateConfig(config, registered.ContainsKey);
                }
                catch (AnimationConfigValidationException error) {
                    throw new InvalidDataException($"{definition.Source}: {error.Message}", error);
                }
            }
            foreach ((string id, AnimationTemplate template) in registered) {
                AnimationTemplateManager.Register(id, template);
            }
            s_animations = resolvedAnimations;
        }

        internal static bool Contains(string name) => s_animations.ContainsKey(name);

        public static AnimationConfig Get(string name) => s_animations.TryGetValue(name, out Definition definition)
            ? Deserialize<AnimationConfig>(definition, s_animationOptions)
            : throw new InvalidDataException($"Unknown animation configuration '{name}'.");

        static T Deserialize<T>(Definition definition, JsonSerializerOptions options) {
            try {
                return definition.Fields.Deserialize<T>(options);
            }
            catch (JsonException error) {
                throw new InvalidDataException($"{definition.Source}: {error.Message}", error);
            }
        }

        static void ReadFile(string source, string content, Dictionary<string, Definition> templates,
            Dictionary<string, Definition> animations) {
            YamlStream yaml = new();
            try {
                yaml.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{source}: {error.Message}", error);
            }
            if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root
                || root.Children.Count == 0) {
                throw new InvalidDataException($"{source}: expected Templates or Animations.");
            }
            foreach ((YamlNode key, YamlNode value) in root.Children) {
                string section = ReadKey(key, source);
                Dictionary<string, Definition> entries = section switch {
                    "Templates" => templates,
                    "Animations" => animations,
                    _ => throw new InvalidDataException($"{source}: unknown section '{section}'.")
                };
                if (value is not YamlMappingNode mapping) {
                    throw new InvalidDataException($"{source}/{section}: expected a mapping.");
                }
                foreach ((YamlNode idNode, YamlNode entry) in mapping.Children) {
                    string id = ReadKey(idNode, source);
                    string location = $"{source}/{section}/{id}";
                    if (entry is not YamlMappingNode fields) {
                        throw new InvalidDataException($"{location}: expected a mapping.");
                    }
                    if (entries.TryGetValue(id, out Definition existing)) {
                        throw new InvalidDataException($"{location}: duplicate ID also defined at '{existing.Source}'.");
                    }
                    JsonObject values = (JsonObject)ReadValue(fields, location);
                    if (values["Layers"] is JsonObject layers) {
                        foreach ((string name, JsonNode layer) in layers.ToArray()) {
                            if (layer is JsonValue scalar && scalar.TryGetValue(out string shorthand) && shorthand == "_") {
                                layers[name] = new JsonObject();
                            }
                        }
                    }
                    entries.Add(id, new Definition(location, values));
                }
            }
        }

        static Dictionary<string, Definition> Resolve(Dictionary<string, Definition> entries) {
            Dictionary<string, Definition> resolved = new(StringComparer.Ordinal);
            HashSet<string> visiting = new(StringComparer.Ordinal);
            foreach (string id in entries.Keys) {
                ResolveEntry(id);
            }
            return resolved;

            Definition ResolveEntry(string id) {
                if (resolved.TryGetValue(id, out Definition existing)) {
                    return existing;
                }
                Definition entry = entries[id];
                if (!visiting.Add(id)) {
                    throw new InvalidDataException($"{entry.Source}: circular inheritance.");
                }
                JsonObject fields = (JsonObject)entry.Fields.DeepClone();
                if (fields.ContainsKey("Inherit")) {
                    if (fields["Inherit"] is not JsonValue value || !value.TryGetValue(out string parent)
                        || !entries.ContainsKey(parent)) {
                        throw new InvalidDataException($"{entry.Source}: unknown parent '{fields["Inherit"]}'.");
                    }
                    fields.Remove("Inherit");
                    JsonObject inherited = (JsonObject)ResolveEntry(parent).Fields.DeepClone();
                    Merge(inherited, fields);
                    fields = inherited;
                }
                visiting.Remove(id);
                Definition result = new(entry.Source, fields);
                resolved.Add(id, result);
                return result;
            }
        }

        static void Merge(JsonObject inherited, JsonObject overrides) {
            foreach ((string key, JsonNode child) in overrides) {
                if (inherited[key] is JsonObject parentMapping && child is JsonObject childMapping) {
                    Merge(parentMapping, childMapping);
                }
                else {
                    inherited[key] = child?.DeepClone();
                }
            }
        }

        static void AssignLayerIndices(JsonObject fields, string source) {
            if (fields["Layers"] is not JsonObject layers) {
                return;
            }
            int index = 0;
            int lastOrder = 0;
            foreach ((string name, JsonNode layer) in layers) {
                if (layer is not JsonObject options) {
                    throw new InvalidDataException($"{source}/Layers/{name}: expected '_' or a mapping.");
                }
                if (options.Remove("Order", out JsonNode order)) {
                    if (order is not JsonValue value || !value.TryGetValue(out int anchor) || anchor <= lastOrder) {
                        throw new InvalidDataException($"{source}/Layers/{name}: expected an increasing positive Order.");
                    }
                    lastOrder = anchor;
                }
                options["Index"] = index++;
            }
        }

        static string ReadKey(YamlNode node, string source) =>
            node is YamlScalarNode { Value: { Length: > 0 } key }
                ? key
                : throw new InvalidDataException($"{source}: expected a nonempty key at {node.Start}.");

        static JsonNode ReadValue(YamlNode node, string source) {
            switch (node) {
                case YamlMappingNode mapping:
                    JsonObject result = new();
                    foreach ((YamlNode key, YamlNode value) in mapping.Children) {
                        string property = ReadKey(key, source);
                        result.Add(property, ReadValue(value, $"{source}/{property}"));
                    }
                    return result;
                case YamlSequenceNode sequence:
                    return new JsonArray(sequence.Children.Select(item => ReadValue(item, source)).ToArray());
                case YamlScalarNode scalar:
                    if (scalar.Style != ScalarStyle.Plain) {
                        return JsonValue.Create(scalar.Value);
                    }
                    string text = scalar.Value;
                    if (text is null or "" or "null" or "~") {
                        return null;
                    }
                    if (text is "true" or "false") {
                        return JsonValue.Create(text == "true");
                    }
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer)) {
                        return JsonValue.Create(integer);
                    }
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && double.IsFinite(number)) {
                        return JsonValue.Create(number);
                    }
                    return JsonValue.Create(text);
                default:
                    throw new InvalidDataException($"{source}: unsupported value at {node.Start}.");
            }
        }
    }
}
