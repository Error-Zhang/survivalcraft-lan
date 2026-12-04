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

        readonly Dictionary<string, (Guid Id, string Description, string Folder)> m_legacyIds = new(StringComparer.Ordinal);
        readonly Dictionary<string, List<string>> m_legacyMembers = new(StringComparer.Ordinal);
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
                string[] fields = line.Split('\t', 4);
                if (fields.Length < 2 || !Guid.TryParseExact(fields[1], "D", out Guid id)
                    || !ids.Add(id) || !m_legacyIds.TryAdd(fields[0], (id, fields.ElementAtOrDefault(2), fields.ElementAtOrDefault(3)))) {
                    throw new InvalidDataException($"Database/LegacyIds.txt: invalid or duplicate identity '{fields[0]}'.");
                }
                string[] path = fields[0].Split('/');
                if (path.Length == 3 && path[0] is "EntityTemplate" or "ProjectTemplate") {
                    string owner = $"{path[0]}/{path[1]}";
                    if (!m_legacyMembers.TryGetValue(owner, out List<string> members)) {
                        members = [];
                        m_legacyMembers.Add(owner, members);
                    }
                    members.Add(path[2]);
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
            Dictionary<(string, string), HashSet<string>> populated = [];
            HashSet<(string, string)> pending = [];
            foreach (Definition definition in m_definitions.Values.Where(item => item.Kind is "EntityTemplate" or "ProjectTemplate")) {
                AddMembers(definition, populated, pending);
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
            string identity = $"{kind}/{name}";
            XElement template = CreateObject(kind, name, identity);
            m_templates.Add((kind, name), template);
            string parent = ReadParent(definition);
            if (parent != null) {
                m_references.Add(new(template, kind, parent, $"{location}/Inherit"));
            }
            switch (kind) {
                case "ComponentTemplate":
                case "SubsystemTemplate":
                    AddParameters(template, fields.Children.Where(entry => ReadName(entry.Key, location) != "Inherit"), identity, location);
                    break;
                case "ProjectTemplate":
                case "EntityTemplate":
                    foreach (YamlNode key in fields.Children.Keys) {
                        string field = ReadName(key, location);
                        if (field != "Inherit"
                            && !(kind == "ProjectTemplate" && field == "Subsystems")
                            && !(kind == "EntityTemplate" && field is ("Loot" or "LootOnFire" or "FoodFactors" or "Components"))) {
                            throw new InvalidDataException($"{location}: unknown field '{field}'.");
                        }
                    }
                    break;
            }
            GetFolder(GetIdentity(identity).Folder ?? "", location).Add(template);
        }

        static string ReadParent(Definition definition) {
            if (Get(definition.Fields, "Inherit") is YamlNode inherit) {
                return ReadName(inherit, $"{definition.Source}/Inherit");
            }
            return definition.Kind switch {
                "ComponentTemplate" when definition.Name != "Component" => "Component",
                "SubsystemTemplate" when definition.Name != "Subsystem" => "Subsystem",
                _ => null
            };
        }

        HashSet<string> AddMembers(Definition definition, Dictionary<(string, string), HashSet<string>> populated,
            HashSet<(string, string)> pending) {
            (string location, string kind, string name, YamlMappingNode fields) = definition;
            if (populated.TryGetValue((kind, name), out HashSet<string> effective)) {
                return effective;
            }
            if (!pending.Add((kind, name))) {
                throw new InvalidDataException($"{location}/Inherit: inheritance cycle.");
            }
            HashSet<string> inherited = new(StringComparer.Ordinal);
            if (ReadParent(definition) is string parent) {
                if (!m_definitions.TryGetValue((kind, parent), out Definition baseDefinition)) {
                    throw new InvalidDataException($"{location}/Inherit: unknown template '{parent}'.");
                }
                inherited = AddMembers(baseDefinition, populated, pending);
            }
            string identity = $"{kind}/{name}";
            bool entity = kind == "EntityTemplate";
            string memberKind = entity ? "ComponentTemplate" : "SubsystemTemplate";
            List<XElement> members = [];
            HashSet<string> declared = new(StringComparer.Ordinal);
            IEnumerable<(string Name, string Template)> declarations = entity
                ? ReadEntityMembers(Get(fields, "Components"), $"{location}/Components")
                : ReadProjectMembers(Get(fields, "Subsystems"), $"{location}/Subsystems");
            foreach ((string member, string source) in declarations) {
                string memberLocation = $"{location}/{(entity ? "Components" : "Subsystems")}/{member}";
                if (!declared.Add(member)) {
                    throw new InvalidDataException($"{memberLocation}: duplicate member.");
                }
                string target = source ?? (inherited.Contains(member) ? null : member);
                if (target != null) {
                    XElement mounted = CreateObject("Member" + memberKind, member, $"{identity}/{member}");
                    members.Add(mounted);
                    m_references.Add(new(mounted, memberKind, target, memberLocation));
                }
            }
            // Keep addressable inherited entries from the former database for legacy patches.
            if (m_legacyMembers.TryGetValue(identity, out List<string> legacy)) {
                HashSet<string> bound = members.Select(item => (string)item.Attribute("Name")).ToHashSet(StringComparer.Ordinal);
                for (int index = 0; index < legacy.Count; index++) {
                    string member = legacy[index];
                    if (inherited.Contains(member) && !bound.Contains(member)) {
                        members.Insert(Math.Min(index, members.Count), CreateObject("Member" + memberKind, member, $"{identity}/{member}"));
                    }
                }
            }
            m_templates[(kind, name)].Add(members);
            effective = new(inherited, StringComparer.Ordinal);
            effective.UnionWith(declared);
            populated.Add((kind, name), effective);
            pending.Remove((kind, name));
            return effective;
        }

        static IEnumerable<(string, string)> ReadEntityMembers(YamlNode node, string location) {
            if (node == null) {
                yield break;
            }
            if (node is not YamlMappingNode fields) {
                throw new InvalidDataException($"{location}: expected a component mapping.");
            }
            foreach ((YamlNode key, YamlNode entry) in fields.Children) {
                string name = ReadName(key, location);
                string itemLocation = $"{location}/{name}";
                if (entry is YamlMappingNode parameters) {
                    YamlNode use = Get(parameters, "Use");
                    yield return (name, use == null ? null : ReadName(use, $"{itemLocation}/Use"));
                }
                else {
                    string source = ReadName(entry, itemLocation);
                    yield return (name, source == "_" ? name : source);
                }
            }
        }

        static IEnumerable<(string, string)> ReadProjectMembers(YamlNode node, string location) {
            if (node == null) {
                yield break;
            }
            if (node is not YamlSequenceNode entries) {
                throw new InvalidDataException($"{location}: expected a list of subsystem names.");
            }
            foreach (YamlNode entry in entries.Children) {
                if (entry is YamlMappingNode { Children.Count: 1 } mapping) {
                    (YamlNode key, YamlNode value) = mapping.Children.Single();
                    string source = ReadName(value, location);
                    yield return (ReadName(key, location), source == "_" ? null : source);
                }
                else {
                    string name = ReadName(entry, location);
                    yield return (name, name);
                }
            }
        }

        void AddParameters(XElement parent, IEnumerable<KeyValuePair<YamlNode, YamlNode>> fields, string identity, string location) {
            foreach ((YamlNode key, YamlNode value) in fields) {
                string name = ReadName(key, location);
                string keyPath = $"{identity}/{name}";
                string fieldLocation = $"{location}/{name}";
                if (value is YamlMappingNode children) {
                    XElement group = CreateObject("ParameterSet", name, keyPath);
                    AddParameters(group, children.Children, keyPath, fieldLocation);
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
            (Guid id, string description, _) = GetIdentity(identity);
            XElement node = new(kind, new XAttribute("Name", name), new XAttribute("Guid", id));
            if (!string.IsNullOrEmpty(description)) {
                node.SetAttributeValue("Description", description);
            }
            return node;
        }

        (Guid Id, string Description, string Folder) GetIdentity(string path) {
            if (m_legacyIds.TryGetValue(path, out var legacy)) {
                return legacy;
            }
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"Survivalcraft/database/{path}"));
            return (new Guid(hash.AsSpan(0, 16)), null, null);
        }

        static string ReadParameterType(YamlNode node, string location) {
            if (!node.Tag.IsEmpty) {
                string tag = node.Tag.Value;
                if (tag.StartsWith('!') && tag.Length > 1) {
                    return tag[1..];
                }
                throw new InvalidDataException($"{location}: use a local type tag such as !float.");
            }
            if (node is YamlSequenceNode vector) {
                return vector.Children.Count switch {
                    2 => "Vector2",
                    3 => "Vector3",
                    _ => throw new InvalidDataException($"{location}: specify the array type.")
                };
            }
            string value = ReadScalar(node, location);
            YamlScalarNode scalar = (YamlScalarNode)node;
            if (scalar.Style == ScalarStyle.Plain) {
                if (value is "true" or "false") {
                    return "bool";
                }
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)) {
                    return "int";
                }
                if ((value.Contains('.') || value.Contains('e') || value.Contains('E'))
                    && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) {
                    return "float";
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
