using System.Xml.Linq;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal static class YamlEntityTemplates {
        public static void Apply(XElement database, string content, string source) {
            YamlStream yaml = new();
            try {
                yaml.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{source}: invalid entity template YAML.", error);
            }
            if (yaml.Documents.Count != 1
                || yaml.Documents[0].RootNode is not YamlMappingNode root
                || root.Children.Count != 1
                || !root.Children.TryGetValue(new YamlScalarNode("Templates"), out YamlNode definitionsNode)
                || definitionsNode is not YamlMappingNode definitions) {
                throw new InvalidDataException($"{source}: expected one document with a Templates mapping.");
            }

            Dictionary<string, YamlMappingNode> templates = [];
            Dictionary<string, string> entityGuids = database.Descendants("EntityTemplate")
                .Select(template => ((string)template.Attribute("Name"), (string)template.Attribute("Guid")))
                .Where(pair => !string.IsNullOrEmpty(pair.Item1) && !string.IsNullOrEmpty(pair.Item2))
                .ToDictionary(pair => pair.Item1, pair => pair.Item2, StringComparer.Ordinal);
            foreach ((YamlNode nameNode, YamlNode definitionNode) in definitions.Children) {
                string name = ReadKey(nameNode, source);
                if (definitionNode is not YamlMappingNode definition || !templates.TryAdd(name, definition)) {
                    throw new InvalidDataException($"{source}/{name}: expected one unique template mapping.");
                }
                if (!entityGuids.ContainsKey(name)) {
                    throw new InvalidDataException($"{source}/{name}: template is not present in Database.xml.");
                }
            }

            Dictionary<string, string> componentGuids = database.Descendants("ComponentTemplate")
                .Select(template => ((string)template.Attribute("Name"), (string)template.Attribute("Guid")))
                .Where(pair => !string.IsNullOrEmpty(pair.Item1) && !string.IsNullOrEmpty(pair.Item2))
                .ToDictionary(pair => pair.Item1, pair => pair.Item2, StringComparer.Ordinal);
            foreach ((string name, YamlMappingNode definition) in templates) {
                ApplyTemplate(database, name, definition, entityGuids, componentGuids, source);
            }
        }

        static void ApplyTemplate(
            XElement database,
            string name,
            YamlMappingNode definition,
            Dictionary<string, string> entityGuids,
            Dictionary<string, string> componentGuids,
            string source) {
            string location = $"{source}/{name}";
            CheckFields(definition, location, "Folder", "Inherit", "Components");
            string guid = entityGuids[name];
            XElement current = database.Descendants("EntityTemplate").SingleOrDefault(template => (string)template.Attribute("Name") == name)
                ?? throw new InvalidDataException($"{location}: template is not present in Database.xml.");
            if (!string.Equals((string)current.Attribute("Guid"), guid, StringComparison.OrdinalIgnoreCase)) {
                throw new InvalidDataException($"{location}: template Guid does not match Database.xml.");
            }
            string folder = ReadString(definition, "Folder", location);
            if (GetPath(current) != folder) {
                throw new InvalidDataException($"{location}/Folder: expected '{GetPath(current)}', found '{folder}'.");
            }

            XElement replacement = new("EntityTemplate",
                new XAttribute("Name", name),
                new XAttribute("Guid", guid));
            if (Get(definition, "Inherit") is YamlNode inheritNode) {
                replacement.SetAttributeValue("InheritanceParent", ResolveReference(inheritNode, entityGuids, $"{location}/Inherit"));
            }

            YamlNode componentsNode = Require(definition, "Components", location);
            if (componentsNode is not YamlSequenceNode components) {
                throw new InvalidDataException($"{location}/Components: expected a sequence.");
            }
            HashSet<string> componentNames = new(StringComparer.Ordinal);
            foreach ((YamlNode componentNode, int index) in components.Children.Select((node, index) => (node, index))) {
                string componentLocation = $"{location}/Components/{index + 1}";
                YamlMappingNode component = Mapping(componentNode, componentLocation);
                CheckFields(component, componentLocation, "Name", "Inherit");
                string componentName = ReadString(component, "Name", componentLocation);
                if (!componentNames.Add(componentName)) {
                    throw new InvalidDataException($"{componentLocation}: duplicate component '{componentName}'.");
                }
                if (!current.Elements("MemberComponentTemplate").Any(item => (string)item.Attribute("Name") == componentName)) {
                    throw new InvalidDataException($"{componentLocation}: component '{componentName}' is not present in Database.xml.");
                }
                string componentGuid = current.Elements("MemberComponentTemplate")
                    .Single(item => (string)item.Attribute("Name") == componentName)
                    .Attribute("Guid").Value;
                XElement child = new("MemberComponentTemplate",
                    new XAttribute("Name", componentName),
                    new XAttribute("Guid", componentGuid));
                if (Get(component, "Inherit") is YamlNode componentInherit) {
                    child.SetAttributeValue(
                        "InheritanceParent",
                        ResolveReference(componentInherit, componentGuids, $"{componentLocation}/Inherit")
                    );
                }
                replacement.Add(child);
            }
            if (componentNames.Count != current.Elements("MemberComponentTemplate").Count()) {
                throw new InvalidDataException($"{location}/Components: component list does not match Database.xml.");
            }
            current.ReplaceWith(replacement);
        }

        static string GetPath(XElement entity) {
            List<string> parts = [];
            foreach (XElement parent in entity.Ancestors().Reverse()) {
                if (parent.Name.LocalName == "Folder" && parent.Attribute("Name") is XAttribute name) {
                    parts.Add(name.Value);
                }
            }
            return string.Join('/', parts);
        }

        static string ResolveReference(YamlNode node, Dictionary<string, string> names, string location) {
            string value = Scalar(node, location);
            if (Guid.TryParse(value, out Guid guid)) {
                return guid.ToString();
            }
            return names.TryGetValue(value, out string reference)
                ? reference
                : throw new InvalidDataException($"{location}: unknown template '{value}'.");
        }

        static void CheckFields(YamlMappingNode fields, string location, params string[] allowed) {
            foreach (YamlNode key in fields.Children.Keys) {
                string name = ReadKey(key, location);
                if (!allowed.Contains(name)) {
                    throw new InvalidDataException($"{location}: unknown field '{name}'.");
                }
            }
        }

        static YamlNode Get(YamlMappingNode fields, string name) =>
            fields.Children.TryGetValue(new YamlScalarNode(name), out YamlNode value) ? value : null;

        static YamlNode Require(YamlMappingNode fields, string name, string location) =>
            Get(fields, name) ?? throw new InvalidDataException($"{location}: missing '{name}'.");

        static YamlMappingNode Mapping(YamlNode node, string location) =>
            node as YamlMappingNode ?? throw new InvalidDataException($"{location}: expected a mapping.");

        static string ReadString(YamlMappingNode fields, string name, string location) =>
            Scalar(Require(fields, name, location), $"{location}/{name}");

        static string ReadKey(YamlNode node, string location) {
            string value = Scalar(node, location);
            return value.Contains('/') ? throw new InvalidDataException($"{location}: names cannot contain '/'.") : value;
        }

        static string Scalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value } && !string.IsNullOrWhiteSpace(value)
                ? value
                : throw new InvalidDataException($"{location}: expected a non-empty scalar.");
    }
}
