using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Engine.Serialization;
using TemplatesDatabase;

namespace GameEntitySystem {
    public readonly record struct TemplateTypeBinding(Type Type, Func<object> Factory = null);

    public class GameDatabase {
        readonly FrozenDictionary<string, TemplateTypeBinding> m_builtinTemplateTypes;
        volatile TemplateCatalog m_templates = new(FrozenDictionary<string, DatabaseObject>.Empty, FrozenDictionary<DatabaseObject, TemplateValues>.Empty);

        public Database Database { get; }


        public DatabaseObjectType ProjectTemplateType { get; }

        public DatabaseObjectType MemberSubsystemTemplateType { get; }

        public DatabaseObjectType SubsystemTemplateType { get; }

        public DatabaseObjectType EntityTemplateType { get; }

        public DatabaseObjectType MemberComponentTemplateType { get; }

        public DatabaseObjectType ComponentTemplateType { get; }

        public DatabaseObjectType ParameterSetType { get; }

        public DatabaseObjectType ParameterType { get; }

        public Action<ValuesDictionary> ApplyEntityTemplateDefaults { get; set; }

        public DatabaseObject FindEntityTemplate(string name, bool throwIfNotFound) {
            if (name != null && m_templates.Entities.TryGetValue(name, out DatabaseObject template)
                && ReferenceEquals(template.NestingParent, Database.Root) && template.Name == name) {
                return template;
            }
            return Database.FindDatabaseObject(name, EntityTemplateType, throwIfNotFound);
        }

        public ValuesDictionary CreateEntityTemplateValues(DatabaseObject template) =>
            m_templates.Values.TryGetValue(template, out TemplateValues snapshot)
                ? snapshot.CreateValues()
                : BuildEntityTemplateValues(template);

        internal ValuesDictionary CreateProjectTemplateValues(DatabaseObject template) {
            if (m_templates.Values.TryGetValue(template, out TemplateValues snapshot)) {
                return snapshot.CreateValues();
            }
            ValuesDictionary values = new();
            values.PopulateFromDatabaseObject(template);
            return values;
        }

        public void PublishTemplates() {
            Dictionary<string, DatabaseObject> entities = new(StringComparer.Ordinal);
            Dictionary<DatabaseObject, TemplateValues> templates = [];
            foreach (DatabaseObject template in Database.Root.GetExplicitNestingChildren(EntityTemplateType, true)) {
                entities.Add(template.Name, template);
                templates.Add(template, new TemplateValues(BuildEntityTemplateValues(template)));
            }
            foreach (DatabaseObject template in Database.Root.GetExplicitNestingChildren(ProjectTemplateType, true)) {
                ValuesDictionary values = new();
                values.PopulateFromDatabaseObject(template);
                SubsystemDependencies.GetLoadOrder(template.Name, values.Values.OfType<ValuesDictionary>()
                    .Where(member => member.DatabaseObject?.Type == MemberSubsystemTemplateType));
                templates.Add(template, new TemplateValues(values));
            }
            m_templates = new TemplateCatalog(entities.ToFrozenDictionary(StringComparer.Ordinal), templates.ToFrozenDictionary());
        }

        sealed record TemplateCatalog(FrozenDictionary<string, DatabaseObject> Entities, FrozenDictionary<DatabaseObject, TemplateValues> Values);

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
                ExceptionDispatchInfo.Throw(exception.InnerException);
                throw;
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
