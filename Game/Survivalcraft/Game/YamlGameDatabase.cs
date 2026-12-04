using System.Globalization;
using Engine.Serialization;
using TemplatesDatabase;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Game {
    internal sealed class YamlGameDatabase {
        sealed record Definition(string Source, string Kind, string Name, YamlMappingNode Fields, string DefaultInherit);
        sealed record Reference(DatabaseObject Node, string TargetKind, string Target, string Location);

        readonly Dictionary<(string Kind, string Name), Definition> m_definitions = [];
        readonly Dictionary<(string Kind, string Name), DatabaseObject> m_templates = [];
        readonly List<Reference> m_references = [];
        readonly Dictionary<string, DatabaseObjectType> m_types = CreateObjectTypes();

        public YamlMappingNode AddFile(string source, string content, string section) {
            YamlStream yaml = new();
            try {
                yaml.Load(new StringReader(content));
            }
            catch (YamlException error) {
                throw new InvalidDataException($"{source}: invalid database YAML.", error);
            }
            if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root
                || Get(root, section) is not YamlMappingNode entries) {
                throw new InvalidDataException($"{source}: expected a {section} mapping.");
            }
            string defaultInherit = null;
            if (section == "Subsystems" && Get(root, "DefaultInherit") is YamlNode inherit) {
                defaultInherit = ReadName(inherit, $"{source}/DefaultInherit");
            }
            if (root.Children.Count != (defaultInherit == null ? 1 : 2)) {
                throw new InvalidDataException($"{source}: unexpected field alongside {section}.");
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
                if (node is not YamlMappingNode fields
                    || !m_definitions.TryAdd((kind, name), new(location, kind, name, fields, defaultInherit))) {
                    throw new InvalidDataException($"{location}: expected a unique template mapping.");
                }
            }
            return entries;
        }

        public Database Build() {
            DatabaseObject root = new(m_types["Root"], "Root");
            Database database = new(root, m_types.Values);
            m_templates.Clear();
            m_references.Clear();
            foreach (Definition definition in m_definitions.Values) {
                AddTemplate(root, definition);
            }
            Dictionary<(string, string), HashSet<string>> populated = [];
            HashSet<(string, string)> pending = [];
            foreach (Definition definition in m_definitions.Values.Where(item => item.Kind is "EntityTemplate" or "ProjectTemplate")) {
                AddMembers(definition, populated, pending);
            }
            foreach (Reference reference in m_references) {
                if (!m_templates.TryGetValue((reference.TargetKind, reference.Target), out DatabaseObject target)) {
                    throw new InvalidDataException($"{reference.Location}: unknown template '{reference.Target}'.");
                }
                if ((reference.Node.Type.Name is "MemberComponentTemplate" or "MemberSubsystemTemplate")
                    && string.IsNullOrEmpty(target.GetNestedValue("Class", string.Empty))) {
                    throw new InvalidDataException($"{reference.Location}: cannot mount abstract template '{reference.Target}'.");
                }
                reference.Node.ExplicitInheritanceParent = target;
            }
            if (m_definitions.Keys.Any(key => key.Kind == "ProjectTemplate")) {
                ValidateBuiltInProject();
            }
            return database;
        }

        void ValidateBuiltInProject() {
            if (!m_templates.TryGetValue(("ProjectTemplate", WorldsManager.WorldProjectTemplateName), out DatabaseObject project)) {
                throw new InvalidDataException($"Missing built-in project template '{WorldsManager.WorldProjectTemplateName}'.");
            }
            foreach (string id in ResourceBindings.Components.Keys) {
                if (!m_templates.ContainsKey(("ComponentTemplate", id))) {
                    throw new InvalidDataException($"Component binding '{id}' has no YAML template.");
                }
            }
            DatabaseObject[] members = project.GetEffectiveNestingChildren(m_types["MemberSubsystemTemplate"], true).ToArray();
            HashSet<string> mountedIds = members.Select(member => member.EffectiveInheritanceParent.Name).ToHashSet(StringComparer.Ordinal);
            HashSet<string> names = members.Select(member => member.Name).ToHashSet(StringComparer.Ordinal);
            foreach ((string id, var binding) in ResourceBindings.Subsystems) {
                if (!m_templates.ContainsKey(("SubsystemTemplate", id))) {
                    throw new InvalidDataException($"Subsystem binding '{id}' has no YAML template.");
                }
                if (!binding.Attribute.OptionalMount && !mountedIds.Contains(id)) {
                    throw new InvalidDataException($"{project.Name}: missing subsystem '{id}'.");
                }
            }
            foreach (DatabaseObject member in members) {
                foreach (string dependency in member.GetNestedValue("Dependencies", Array.Empty<string>())) {
                    if (!names.Contains(dependency)) {
                        throw new InvalidDataException($"{project.Name}/{member.Name}/Dependencies: unknown subsystem mount '{dependency}'.");
                    }
                }
            }
        }

        void AddTemplate(DatabaseObject root, Definition definition) {
            (string location, string kind, string name, YamlMappingNode fields, _) = definition;
            DatabaseObject template = new(m_types[kind], name) { NestingParent = root };
            m_templates.Add((kind, name), template);
            string parent = ReadParent(definition);
            if (parent != null) {
                m_references.Add(new(template, kind, parent, $"{location}/Inherit"));
            }
            switch (kind) {
                case "ComponentTemplate":
                    AddBoundParameters(template, definition, ResourceBindings.Components, hasDependencies: false);
                    break;
                case "SubsystemTemplate":
                    AddBoundParameters(template, definition, ResourceBindings.Subsystems, hasDependencies: true);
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
        }

        static string ReadParent(Definition definition) {
            if (Get(definition.Fields, "Inherit") is YamlNode inherit) {
                return ReadName(inherit, $"{definition.Source}/Inherit");
            }
            return definition.Kind switch {
                "ComponentTemplate" when definition.Name != "Component" => "Component",
                "SubsystemTemplate" when definition.Name != "Subsystem" => definition.DefaultInherit ?? "Subsystem",
                _ => null
            };
        }

        HashSet<string> AddMembers(Definition definition, Dictionary<(string, string), HashSet<string>> populated,
            HashSet<(string, string)> pending) {
            (string location, string kind, string name, YamlMappingNode fields, _) = definition;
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
            bool entity = kind == "EntityTemplate";
            string memberKind = entity ? "ComponentTemplate" : "SubsystemTemplate";
            DatabaseObject template = m_templates[(kind, name)];
            HashSet<string> declared = new(StringComparer.Ordinal);
            IEnumerable<(string Name, string Template)> declarations = entity
                ? ReadEntityComponents(Get(fields, "Components"), $"{location}/Components")
                    .Select(component => (component.Name, component.Template))
                : ReadProjectMembers(Get(fields, "Subsystems"), $"{location}/Subsystems");
            foreach ((string member, string source) in declarations) {
                string memberLocation = $"{location}/{(entity ? "Components" : "Subsystems")}/{member}";
                if (!declared.Add(member)) {
                    throw new InvalidDataException($"{memberLocation}: duplicate member.");
                }
                string target = source ?? (inherited.Contains(member) ? null : member);
                if (target != null) {
                    DatabaseObject mounted = new(m_types["Member" + memberKind], member) { NestingParent = template };
                    m_references.Add(new(mounted, memberKind, target, memberLocation));
                }
            }
            effective = new(inherited, StringComparer.Ordinal);
            effective.UnionWith(declared);
            populated.Add((kind, name), effective);
            pending.Remove((kind, name));
            return effective;
        }

        internal static IEnumerable<(string Name, string Template, YamlMappingNode Parameters)> ReadEntityComponents(
            YamlNode node, string location) {
            HashSet<string> names = new(StringComparer.Ordinal);
            foreach ((YamlNode key, YamlNode entry) in ReadComponentEntries(node, location)) {
                string name = ReadName(key, location);
                string itemLocation = $"{location}/{name}";
                if (!names.Add(name)) {
                    throw new InvalidDataException($"{itemLocation}: duplicate component.");
                }
                if (entry is YamlMappingNode parameters) {
                    if (Get(parameters, "Class") != null) {
                        throw new InvalidDataException($"{itemLocation}/Class: select a component template with Use.");
                    }
                    YamlNode use = Get(parameters, "Use");
                    yield return (name, use == null ? null : ReadName(use, $"{itemLocation}/Use"), parameters);
                }
                else {
                    string source = entry == null ? name : ReadName(entry, itemLocation);
                    yield return (name, source == "_" ? name : source, null);
                }
            }
        }

        static IEnumerable<(YamlNode Key, YamlNode Value)> ReadComponentEntries(YamlNode node, string location) {
            if (node is YamlMappingNode mapping) {
                foreach ((YamlNode key, YamlNode value) in mapping.Children) {
                    yield return (key, value);
                }
            }
            else if (node is YamlSequenceNode entries) {
                foreach (YamlNode entry in entries.Children) {
                    if (entry is YamlScalarNode) {
                        yield return (entry, null);
                    }
                    else if (entry is YamlMappingNode { Children.Count: 1 } component) {
                        (YamlNode key, YamlNode value) = component.Children.Single();
                        yield return (key, value);
                    }
                    else {
                        throw new InvalidDataException($"{location}: expected a component name or single-component mapping at {entry.Start}.");
                    }
                }
            }
            else if (node != null) {
                throw new InvalidDataException($"{location}: expected a list of components.");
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

        void AddBoundParameters<TAttribute>(DatabaseObject template, Definition definition,
            IReadOnlyDictionary<string, ResourceBindings.Binding<TAttribute>> bindings, bool hasDependencies)
            where TAttribute : ResourceBindingAttribute {
            string location = definition.Source;
            YamlMappingNode fields = definition.Fields;
            bool abstractTemplate = false;
            if (Get(fields, "Abstract") is YamlNode abstractNode
                && !bool.TryParse(ReadScalar(abstractNode, $"{location}/Abstract"), out abstractTemplate)) {
                throw new InvalidDataException($"{location}/Abstract: expected true or false.");
            }
            if (Get(fields, "Class") != null) {
                throw new InvalidDataException($"{location}/Class: bind the template ID with {typeof(TAttribute).Name}.");
            }
            bool hasBinding = bindings.TryGetValue(definition.Name, out var binding);
            if (abstractTemplate == hasBinding) {
                throw new InvalidDataException(abstractTemplate
                    ? $"{location}: an abstract template cannot bind a class."
                    : $"{location}: no class declares {typeof(TAttribute).Name} with ID '{definition.Name}'.");
            }
            template.SetNestedValue("Class", binding?.Type.FullName ?? string.Empty);
            if (hasDependencies && Get(fields, "Dependencies") is YamlNode dependencyNode) {
                if (dependencyNode is not YamlSequenceNode dependencies) {
                    throw new InvalidDataException($"{location}/Dependencies: expected an array of subsystem names.");
                }
                string[] names = dependencies.Children.Select(node => ReadName(node, $"{location}/Dependencies")).ToArray();
                template.SetNestedValue("Dependencies", names);
            }
            AddParameters(template, fields.Children.Where(entry => {
                string name = ReadName(entry.Key, location);
                return name is not ("Inherit" or "Abstract") && (!hasDependencies || name != "Dependencies");
            }), location);
        }

        void AddParameters(DatabaseObject parent, IEnumerable<KeyValuePair<YamlNode, YamlNode>> fields, string location) {
            foreach ((YamlNode key, YamlNode value) in fields) {
                string name = ReadName(key, location);
                string fieldLocation = $"{location}/{name}";
                if (value is YamlMappingNode children) {
                    DatabaseObject group = new(m_types["ParameterSet"], name) { NestingParent = parent };
                    AddParameters(group, children.Children, fieldLocation);
                    continue;
                }
                string type = ReadParameterType(value, fieldLocation);
                DatabaseObject parameter = new(m_types["Parameter"], name, ReadParameterValue(value, type, fieldLocation));
                parameter.NestingParent = parent;
            }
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

        static object ReadParameterValue(YamlNode node, string typeName, string location) {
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
            return converted;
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

        static Dictionary<string, DatabaseObjectType> CreateObjectTypes() {
            const string parameterParents =
                "SubsystemTemplate,MemberSubsystemTemplate,EntityTemplate,ComponentTemplate,MemberComponentTemplate,ParameterSet";
            (string Name, string Nesting, string Inheritance, bool HoldsValue, bool HasParameters)[] schema = [
                ("Root", "", "", false, false),
                ("ProjectTemplate", "Root", "ProjectTemplate", false, true),
                ("SubsystemTemplate", "Root", "SubsystemTemplate", false, true),
                ("MemberSubsystemTemplate", "ProjectTemplate", "SubsystemTemplate", false, true),
                ("EntityTemplate", "Root", "EntityTemplate", false, true),
                ("ComponentTemplate", "Root", "ComponentTemplate", false, true),
                ("MemberComponentTemplate", "EntityTemplate", "ComponentTemplate", false, true),
                ("ParameterSet", parameterParents, "SubsystemTemplate,MemberComponentTemplate", false, true),
                ("Parameter", parameterParents, "", true, false)
            ];
            Dictionary<string, DatabaseObjectType> types = schema.ToDictionary(entry => entry.Name,
                entry => new DatabaseObjectType(entry.Name, entry.HoldsValue), StringComparer.Ordinal);
            foreach (var entry in schema) {
                types[entry.Name].InitializeRelations(
                    entry.Nesting.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => types[name]),
                    entry.Inheritance.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(name => types[name]),
                    entry.HasParameters ? types["Parameter"] : null);
            }
            return types;
        }
    }
}
