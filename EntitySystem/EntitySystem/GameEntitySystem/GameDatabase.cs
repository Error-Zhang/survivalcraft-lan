using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using Engine.Serialization;
using TemplatesDatabase;

namespace GameEntitySystem {
    public readonly record struct TemplateTypeBinding(Type Type, Func<object> Factory = null);

    public class GameDatabase {
        readonly FrozenDictionary<string, TemplateTypeBinding> m_builtinTemplateTypes;
        volatile FrozenDictionary<DatabaseObject, TemplateValues> m_templates = FrozenDictionary<DatabaseObject, TemplateValues>.Empty;

        public Database Database { get; set; }


        public DatabaseObjectType ProjectTemplateType { get; set; }

        public DatabaseObjectType MemberSubsystemTemplateType { get; set; }

        public DatabaseObjectType SubsystemTemplateType { get; set; }

        public DatabaseObjectType EntityTemplateType { get; set; }

        public DatabaseObjectType MemberComponentTemplateType { get; set; }

        public DatabaseObjectType ComponentTemplateType { get; set; }

        public DatabaseObjectType ParameterSetType { get; set; }

        public DatabaseObjectType ParameterType { get; set; }

        public Action<ValuesDictionary> ApplyEntityTemplateDefaults { get; set; }

        public ValuesDictionary CreateEntityTemplateValues(DatabaseObject template) {
            return m_templates.TryGetValue(template, out TemplateValues snapshot)
                ? snapshot.CreateValues()
                : BuildEntityTemplateValues(template);
        }

        internal ValuesDictionary CreateProjectTemplateValues(DatabaseObject template) {
            if (m_templates.TryGetValue(template, out TemplateValues snapshot)) {
                return snapshot.CreateValues();
            }
            ValuesDictionary values = new();
            values.PopulateFromDatabaseObject(template);
            return values;
        }

        public void PublishTemplates() {
            Dictionary<DatabaseObject, TemplateValues> templates = [];
            foreach (DatabaseObject template in Database.Root.GetExplicitNestingChildren(EntityTemplateType, true)) {
                templates.Add(template, new TemplateValues(BuildEntityTemplateValues(template)));
            }
            foreach (DatabaseObject template in Database.Root.GetExplicitNestingChildren(ProjectTemplateType, true)) {
                ValuesDictionary values = new();
                values.PopulateFromDatabaseObject(template);
                SubsystemDependencies.GetLoadOrder(template.Name, values.Values.OfType<ValuesDictionary>()
                    .Where(member => member.DatabaseObject?.Type == MemberSubsystemTemplateType));
                templates.Add(template, new TemplateValues(values));
            }
            m_templates = templates.ToFrozenDictionary();
        }

        ValuesDictionary BuildEntityTemplateValues(DatabaseObject template) {
            ValuesDictionary values = new();
            values.PopulateFromDatabaseObject(template);
            ApplyEntityTemplateDefaults?.Invoke(values);
            return values;
        }

        sealed class TemplateValues {
            readonly DatabaseObject m_template;
            readonly ImmutableArray<KeyValuePair<string, object>> m_entries;

            public TemplateValues(ValuesDictionary values) {
                m_template = values.DatabaseObject;
                var entries = ImmutableArray.CreateBuilder<KeyValuePair<string, object>>(values.Count);
                foreach ((string key, object value) in values) {
                    entries.Add(new(key, value switch {
                        ValuesDictionary member => new TemplateValues(member),
                        Array array => array.Clone(),
                        _ => value
                    }));
                }
                m_entries = entries.MoveToImmutable();
            }

            public ValuesDictionary CreateValues() {
                ValuesDictionary values = new() { DatabaseObject = m_template };
                values.EnsureCapacity(m_entries.Length);
                foreach ((string key, object value) in m_entries) {
                    values.Add(key, value switch {
                        TemplateValues member => member.CreateValues(),
                        Array array => array.Clone(),
                        _ => value
                    });
                }
                return values;
            }
        }

        public Type ResolveTemplateType(string className, bool skipSystemAssemblies, bool throwIfNotFound) =>
            m_builtinTemplateTypes.TryGetValue(className, out TemplateTypeBinding binding)
                ? binding.Type
                : TypeCache.FindType(className, skipSystemAssemblies, throwIfNotFound);

        internal object CreateTemplateInstance(string className, Type type) {
            if (m_builtinTemplateTypes.TryGetValue(className, out TemplateTypeBinding binding) && binding.Factory != null) {
                return binding.Factory();
            }
            try {
#pragma warning disable IL2072
                return Activator.CreateInstance(type);
#pragma warning restore IL2072
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null) {
                throw exception.InnerException;
            }
        }

        internal bool UsesBuiltInLoadOrder(string className, Type type) =>
            type.Namespace == "Game" || m_builtinTemplateTypes.ContainsKey(className);

        public GameDatabase(Database database) : this(database, FrozenDictionary<string, TemplateTypeBinding>.Empty) { }

        public GameDatabase(Database database, IReadOnlyDictionary<string, TemplateTypeBinding> builtInTemplateTypes) {
            m_builtinTemplateTypes = builtInTemplateTypes.ToFrozenDictionary(StringComparer.Ordinal);
            Database = database;
            ProjectTemplateType = database.FindDatabaseObjectType("ProjectTemplate", true);
            MemberSubsystemTemplateType = database.FindDatabaseObjectType("MemberSubsystemTemplate", true);
            SubsystemTemplateType = database.FindDatabaseObjectType("SubsystemTemplate", true);
            EntityTemplateType = database.FindDatabaseObjectType("EntityTemplate", true);
            MemberComponentTemplateType = database.FindDatabaseObjectType("MemberComponentTemplate", true);
            ComponentTemplateType = database.FindDatabaseObjectType("ComponentTemplate", true);
            ParameterSetType = database.FindDatabaseObjectType("ParameterSet", true);
            ParameterType = database.FindDatabaseObjectType("Parameter", true);
        }
    }
}
