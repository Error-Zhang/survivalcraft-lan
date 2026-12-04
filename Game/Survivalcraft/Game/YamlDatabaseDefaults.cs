using System.Xml.Linq;
using Engine.Serialization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class YamlDatabaseDefaults {
        public static void Apply(XElement database, string rootName, string templateName, IEnumerable<(string Path, string Content)> files) {
            XElement objects = database.Element("DatabaseObjects")
                ?? throw new InvalidDataException("Database.xml: missing DatabaseObjects.");
            Dictionary<string, XElement> targets = new(StringComparer.Ordinal);
            foreach (XElement template in objects.Descendants(templateName)) {
                foreach (XElement parameter in template.Descendants("Parameter").Where(p => p.Attribute("Value") == null)) {
                    string key = string.Join('/', parameter.AncestorsAndSelf().TakeWhile(node => node != template).Reverse()
                        .Prepend(template).Select(node => (string)node.Attribute("Name")));
                    if (!targets.TryAdd(key, parameter)) {
                        throw new InvalidDataException($"Database.xml: duplicate parameter '{key}' in {rootName}.");
                    }
                }
            }
            if (targets.Count == 0) {
                return;
            }

            List<(XElement Parameter, string Value)> values = [];
            HashSet<string> templates = new(StringComparer.Ordinal);
            foreach ((string path, string content) in files) {
                YamlStream yaml = new();
                try {
                    yaml.Load(new StringReader(content));
                }
                catch (YamlException error) {
                    throw new InvalidDataException($"{path}: invalid {rootName} defaults YAML.", error);
                }
                if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root
                    || root.Children.Count != 1 || !root.Children.TryGetValue(new YamlScalarNode(rootName), out YamlNode definitions)
                    || definitions is not YamlMappingNode mapping) {
                    throw new InvalidDataException($"{path}: expected one document with a {rootName} mapping.");
                }
                foreach ((YamlNode nameNode, YamlNode fields) in mapping.Children) {
                    string name = ReadKey(nameNode, path);
                    if (!templates.Add(name)) {
                        throw new InvalidDataException($"{path}: duplicate template '{name}'.");
                    }
                    if (fields is YamlMappingNode) {
                        ReadDefaults(fields, name, path, targets, values);
                    }
                    else {
                        ReadParameter(fields, $"{name}/{name}", $"{path}/{name}", targets, values);
                    }
                }
            }
            if (targets.Count > 0) {
                throw new InvalidDataException($"Database.xml: missing {rootName} YAML defaults for {string.Join(", ", targets.Keys.Order(StringComparer.Ordinal))}.");
            }
            foreach ((XElement parameter, string value) in values) {
                parameter.SetAttributeValue("Value", value);
            }
        }

        static void ReadDefaults(YamlNode node, string key, string source, Dictionary<string, XElement> targets,
            List<(XElement Parameter, string Value)> values) {
            if (node is not YamlMappingNode { Children.Count: > 0 } fields) {
                throw new InvalidDataException($"{source}/{key}: expected a non-empty parameter mapping.");
            }
            foreach ((YamlNode name, YamlNode value) in fields.Children) {
                string field = $"{key}/{ReadKey(name, $"{source}/{key}")}";
                if (value is YamlMappingNode) {
                    if (!targets.Keys.Any(name => name.StartsWith(field + "/", StringComparison.Ordinal))) {
                        throw new InvalidDataException($"{source}/{field}: no corresponding parameter group in Database.xml.");
                    }
                    ReadDefaults(value, field, source, targets, values);
                    continue;
                }
                ReadParameter(value, field, $"{source}/{field}", targets, values);
            }
        }

        static void ReadParameter(YamlNode value, string key, string location, Dictionary<string, XElement> targets,
            List<(XElement Parameter, string Value)> values) {
            if (!targets.Remove(key, out XElement parameter)) {
                throw new InvalidDataException($"{location}: no corresponding parameter without Value in Database.xml.");
            }
            values.Add((parameter, ReadValue(value, (string)parameter.Attribute("Type"), location)));
        }

        static string ReadKey(YamlNode node, string source) =>
            node is YamlScalarNode { Value: { Length: > 0 } name } && !string.IsNullOrWhiteSpace(name) && !name.Contains('/')
                ? name : throw new InvalidDataException($"{source}: expected a parameter or template name.");

        static string ReadValue(YamlNode node, string typeName, string location) {
            string text;
            int vectorSize = typeName switch {
                "Point2" or "Vector2" => 2,
                "Point3" or "Vector3" => 3,
                "Color" or "Quaternion" => 4,
                _ => 0
            };
            if (vectorSize > 0) {
                if (node is not YamlSequenceNode vector || vector.Children.Count != vectorSize
                    || vector.Children.Any(part => part is not YamlScalarNode { Value: not null })) {
                    throw new InvalidDataException($"{location}: expected an array of {vectorSize} coordinates.");
                }
                text = string.Join(',', vector.Children.Cast<YamlScalarNode>().Select(part => part.Value));
            }
            else if (node is YamlScalarNode { Value: string scalar }) {
                text = scalar;
            }
            else {
                throw new InvalidDataException($"{location}: expected a scalar of type '{typeName}'.");
            }
            Type type = string.IsNullOrEmpty(typeName) ? null : TypeCache.FindType(typeName, false, false);
            if (type == null || !HumanReadableConverter.TryConvertFromString(type, text, out object converted)) {
                throw new InvalidDataException($"{location}: invalid {typeName} value '{text}'.");
            }
            return converted is bool boolean ? boolean.ToString() : text;
        }
    }
}
