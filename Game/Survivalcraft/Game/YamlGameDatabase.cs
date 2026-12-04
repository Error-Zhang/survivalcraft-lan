using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Engine.Serialization;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlGameDatabase {
        sealed record Definition(string Source, string Kind, string Name, YamlMappingNode Fields);
        sealed record Reference(XElement Node, string TargetKind, string Target, string Location);

        readonly Dictionary<string, (Guid Id, string Description)> m_legacyIds = new(StringComparer.Ordinal);
        readonly Dictionary<(string Kind, string Name), Definition> m_definitions = [];
        readonly Dictionary<string, XElement> m_folders = new(StringComparer.Ordinal);
        readonly Dictionary<(string Kind, string Name), XElement> m_templates = [];
        readonly List<Reference> m_references = [];

        public YamlGameDatabase(string legacyIds) {
            using StringReader reader = new(legacyIds);
            HashSet<Guid> ids = [];
            for (string line = reader.ReadLine(); line != null; line = reader.ReadLine()) {
                if (line.Length == 0 || line.StartsWith('#')) {
                    continue;
                }
                string[] fields = line.Split('\t', 3);
                if (fields.Length < 2 || !Guid.TryParseExact(fields[1], "D", out Guid id)
                    || !ids.Add(id) || !m_legacyIds.TryAdd(fields[0], (id, fields.ElementAtOrDefault(2)))) {
                    throw new InvalidDataException($"Database/LegacyIds.txt: invalid or duplicate identity '{fields[0]}'.");
                }
            }
        }

        public YamlMappingNode AddFile(string source, string content, string section) {
            YamlStream yaml = new();
            try {
                yaml.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{source}: invalid database YAML.", error);
            }
            if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root
                || root.Children.Count != 1 || Get(root, section) is not YamlMappingNode entries) {
                throw new InvalidDataException($"{source}: expected a {section} mapping.");
            }
            string kind = section switch {
                "Components" => "ComponentTemplate",
                "Subsystems" => "SubsystemTemplate",
                "Creatures" => "EntityTemplate",
                "Projects" => "ProjectTemplate",
                _ => throw new ArgumentOutOfRangeException(nameof(section))
            };
            foreach ((YamlNode key, YamlNode node) in entries.Children) {
                string name = ReadName(key, source);
                string location = $"{source}/{name}";
                if (node is not YamlMappingNode fields || !m_definitions.TryAdd((kind, name), new(location, kind, name, fields))) {
                    throw new InvalidDataException($"{location}: expected a unique template mapping.");
                }
            }
            return entries;
        }

        public XElement Build() {
            XElement objects = new("DatabaseObjects", new XAttribute("RootGuid", GetIdentity("Root").Id));
            m_folders.Clear();
            m_templates.Clear();
            m_references.Clear();
            m_folders.Add("", objects);
            foreach (Definition definition in m_definitions.Values) {
                AddTemplate(definition);
            }
            foreach (Reference reference in m_references) {
                if (!m_templates.TryGetValue((reference.TargetKind, reference.Target), out XElement target)) {
                    throw new InvalidDataException($"{reference.Location}: unknown template '{reference.Target}'.");
                }
                reference.Node.SetAttributeValue("InheritanceParent", (string)target.Attribute("Guid"));
            }
            return new XElement("Database", CreateObjectTypes(),
                new XElement("Assemblies",
                    new XElement("Assembly", new XAttribute("Name", "Engine")),
                    new XElement("Assembly", new XAttribute("Name", "Survivalcraft"))),
                objects);
        }

        void AddTemplate(Definition definition) {
            (string location, string kind, string name, YamlMappingNode fields) = definition;
            string memberField = kind switch {
                "EntityTemplate" => "Mounts",
                "ProjectTemplate" => "Subsystems",
                _ => null
            };
            foreach (YamlNode key in fields.Children.Keys) {
                string field = ReadName(key, location);
                if (field is "Folder" or "Inherit" or "Description" || field == memberField
                    || (field == "Parameters" && kind != "ProjectTemplate")
                    || (kind == "EntityTemplate" && field is ("Loot" or "LootOnFire" or "FoodFactors" or "Components"))) {
                    continue;
                }
                throw new InvalidDataException($"{location}: unknown field '{field}'.");
            }
            string identity = $"{kind}/{name}";
            XElement template = CreateObject(kind, name, identity);
            m_templates.Add((kind, name), template);
            if (Get(fields, "Description") is YamlNode description) {
                template.SetAttributeValue("Description", ReadScalar(description, $"{location}/Description"));
            }
            if (Get(fields, "Inherit") is YamlNode inherit) {
                m_references.Add(new(template, kind, ReadName(inherit, $"{location}/Inherit"), $"{location}/Inherit"));
            }
            AddParameters(template, Get(fields, "Parameters"), identity, $"{location}/Parameters");
            if (memberField != null && Get(fields, memberField) is YamlNode members) {
                string memberKind = kind == "EntityTemplate" ? "ComponentTemplate" : "SubsystemTemplate";
                AddMounts(template, members, memberKind, identity, $"{location}/{memberField}");
            }
            string folder = Get(fields, "Folder") is YamlNode folderNode
                ? ReadScalar(folderNode, $"{location}/Folder")
                : "";
            GetFolder(folder, location).Add(template);
        }

        void AddMounts(XElement template, YamlNode node, string kind, string identity, string location) {
            if (node is not YamlSequenceNode members) {
                throw new InvalidDataException($"{location}: expected a list of template names or mappings.");
            }
            HashSet<string> names = new(StringComparer.Ordinal);
            for (int index = 0; index < members.Children.Count; index++) {
                string itemLocation = $"{location}/{index + 1}";
                YamlNode entry = members.Children[index];
                string name;
                string target;
                if (entry is YamlMappingNode { Children.Count: 1 } mapping) {
                    (YamlNode key, YamlNode value) = mapping.Children.Single();
                    name = ReadName(key, itemLocation);
                    target = ReadName(value, itemLocation);
                }
                else {
                    name = target = ReadName(entry, itemLocation);
                }
                if (!names.Add(name)) {
                    throw new InvalidDataException($"{itemLocation}: duplicate mount '{name}'.");
                }
                XElement member = CreateObject("Member" + kind, name, $"{identity}/{name}");
                if (target != "_") {
                    m_references.Add(new(member, kind, target, itemLocation));
                }
                template.Add(member);
            }
        }

        void AddParameters(XElement parent, YamlNode node, string identity, string location) {
            if (node == null) {
                return;
            }
            if (node is not YamlMappingNode fields) {
                throw new InvalidDataException($"{location}: expected a parameter mapping.");
            }
            foreach ((YamlNode key, YamlNode value) in fields.Children) {
                string name = ReadName(key, location);
                string keyPath = $"{identity}/{name}";
                string fieldLocation = $"{location}/{name}";
                if (value is YamlMappingNode) {
                    XElement group = CreateObject("ParameterSet", name, keyPath);
                    AddParameters(group, value, keyPath, fieldLocation);
                    parent.Add(group);
                    continue;
                }
                string type = ReadParameterType(value, fieldLocation);
                XElement parameter = CreateObject("Parameter", name, keyPath);
                parameter.SetAttributeValue("Type", type);
                parameter.SetAttributeValue("Value", ReadParameterValue(value, type, fieldLocation));
                parent.Add(parameter);
            }
        }

        XElement GetFolder(string path, string location) {
            if (m_folders.TryGetValue(path, out XElement folder)) {
                return folder;
            }
            if (path.Split('/').Any(string.IsNullOrWhiteSpace)) {
                throw new InvalidDataException($"{location}/Folder: invalid folder path '{path}'.");
            }
            int separator = path.LastIndexOf('/');
            XElement parent = GetFolder(separator < 0 ? "" : path[..separator], location);
            folder = CreateObject("Folder", path[(separator + 1)..], $"Folder/{path}");
            parent.Add(folder);
            m_folders.Add(path, folder);
            return folder;
        }

        XElement CreateObject(string kind, string name, string identity) {
            (Guid id, string description) = GetIdentity(identity);
            XElement node = new(kind, new XAttribute("Name", name), new XAttribute("Guid", id));
            if (description != null) {
                node.SetAttributeValue("Description", description);
            }
            return node;
        }

        (Guid Id, string Description) GetIdentity(string path) {
            if (m_legacyIds.TryGetValue(path, out var legacy)) {
                return legacy;
            }
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"Survivalcraft/database/{path}"));
            return (new Guid(hash.AsSpan(0, 16)), null);
        }

        static string ReadParameterType(YamlNode node, string location) {
            if (!node.Tag.IsEmpty) {
                string tag = node.Tag.Value;
                if (tag.StartsWith('!') && tag.Length > 1) {
                    return tag[1..];
                }
                throw new InvalidDataException($"{location}: use a local type tag such as !float.");
            }
            if (node is not YamlScalarNode { Value: string value } scalar) {
                throw new InvalidDataException($"{location}: arrays need a type tag such as !Vector3.");
            }
            if (scalar.Style == ScalarStyle.Plain) {
                if (value is "true" or "false") {
                    return "bool";
                }
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) {
                    return "int";
                }
            }
            return "string";
        }

        static string ReadParameterValue(YamlNode node, string typeName, string location) {
            int vectorSize = typeName switch {
                "Point2" or "Vector2" => 2,
                "Point3" or "Vector3" => 3,
                "Color" or "Quaternion" => 4,
                _ => 0
            };
            string text;
            if (vectorSize > 0) {
                if (node is not YamlSequenceNode vector || vector.Children.Count != vectorSize
                    || vector.Children.Any(part => part is not YamlScalarNode { Value: not null })) {
                    throw new InvalidDataException($"{location}: expected an array of {vectorSize} coordinates.");
                }
                text = string.Join(',', vector.Children.Cast<YamlScalarNode>().Select(part => part.Value));
            }
            else {
                text = ReadScalar(node, location);
            }
            Type type = TypeCache.FindType(typeName, false, false);
            if (type == null || !HumanReadableConverter.TryConvertFromString(type, text, out object converted)) {
                throw new InvalidDataException($"{location}: invalid {typeName} value '{text}'.");
            }
            return converted is bool boolean ? boolean.ToString() : text;
        }

        static YamlNode Get(YamlMappingNode fields, string name) =>
            fields.Children.TryGetValue(new YamlScalarNode(name), out YamlNode value) ? value : null;

        static string ReadScalar(YamlNode node, string location) =>
            node is YamlScalarNode { Value: string value }
                ? value
                : throw new InvalidDataException($"{location}: expected a scalar.");

        static string ReadName(YamlNode node, string location) {
            string name = ReadScalar(node, location);
            if (string.IsNullOrWhiteSpace(name) || name.Contains('/')) {
                throw new InvalidDataException($"{location}: invalid name '{name}'.");
            }
            return name;
        }

        static XElement CreateObjectTypes() => new("DatabaseObjectTypes",
            ObjectType("Root", "Root", 0),
            ObjectType("Folder", "Folder", 1, nesting: "Root,Folder"),
            ObjectType("ProjectTemplate", "Project", 2, "Root,Folder", "ProjectTemplate", "Parameter"),
            ObjectType("MemberSubsystemTemplate", "MemberSubsystem", 3, "ProjectTemplate", "SubsystemTemplate", "Parameter", mustInherit: true),
            ObjectType("SubsystemTemplate", "Subsystem", 4, "Root,Folder", "SubsystemTemplate", "Parameter"),
            ObjectType("EntityTemplate", "Entity", 5, "Root,Folder", "EntityTemplate", "Parameter"),
            ObjectType("ComponentTemplate", "Component", 6, "Root,Folder", "ComponentTemplate", "Parameter"),
            ObjectType("MemberComponentTemplate", "MemberComponent", 7, "EntityTemplate", "ComponentTemplate", "Parameter", mustInherit: true),
            ObjectType("ParameterSet", "ParameterSet", 8,
                "SubsystemTemplate,MemberSubsystemTemplate,EntityTemplate,ComponentTemplate,MemberComponentTemplate,ParameterSet",
                "SubsystemTemplate,MemberComponentTemplate", "Parameter"),
            ObjectType("Parameter", "Parameter", 9,
                "SubsystemTemplate,MemberSubsystemTemplate,EntityTemplate,ComponentTemplate,MemberComponentTemplate,ParameterSet",
                supportsValue: true));

        static XElement ObjectType(string name, string instanceName, int order, string nesting = "", string inheritance = "",
            string nestedValue = "", bool supportsValue = false, bool mustInherit = false) => new("DatabaseObjectType",
                new XAttribute("Name", name),
                new XAttribute("DefaultInstanceName", instanceName),
                new XAttribute("IconName", name == "Root" ? "" : name),
                new XAttribute("Order", order),
                new XAttribute("SupportsValue", supportsValue),
                new XAttribute("MustInherit", mustInherit),
                new XAttribute("NameLengthLimit", 256),
                new XAttribute("SaveStandalone", false),
                new XAttribute("AllowedNestingParents", nesting),
                new XAttribute("AllowedInheritanceParents", inheritance),
                new XAttribute("NestedValueType", nestedValue));
    }
}
