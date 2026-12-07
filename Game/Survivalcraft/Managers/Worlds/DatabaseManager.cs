using System.Collections.Frozen;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public static class DatabaseManager {
        static volatile DatabasePublication m_publication;

        public static GameDatabase GameDatabase => m_publication?.Database ?? throw new InvalidOperationException("Database not loaded.");

        public static IReadOnlyList<ValuesDictionary> EntitiesValuesDictionaries => m_publication?.OrderedPreviews ?? [];

        public static void Load(Database database) {
            GameDatabase gameDatabase = new(database, ResourceBindings.TemplateBindings) {
                ApplyEntityTemplateDefaults = EntityResourceManager.ApplyOverrides
            };
            foreach (ModLoader loader in ModsManager.ModLoaders) {
                loader.ConfigureDatabase(gameDatabase);
            }
            gameDatabase.PublishTemplates();
            Dictionary<string, ValuesDictionary> entityValues = [];
            foreach (DatabaseObject explicitNestingChild in gameDatabase.Database.Root.GetExplicitNestingChildren(
                    gameDatabase.EntityTemplateType,
                    false
                )) {
                entityValues.Add(explicitNestingChild.Name, gameDatabase.CreateEntityTemplateValues(explicitNestingChild));
            }
            m_publication = new DatabasePublication(
                gameDatabase,
                entityValues.ToFrozenDictionary(StringComparer.Ordinal),
                Array.AsReadOnly(entityValues.Values.ToArray())
            );
        }

        public static ValuesDictionary FindEntityValuesDictionary(string entityTemplateName, bool throwIfNotFound) {
            if (m_publication is { } publication && publication.Previews.TryGetValue(entityTemplateName, out ValuesDictionary value)) {
                return value;
            }
            if (throwIfNotFound) {
                throw new InvalidOperationException($"EntityTemplate \"{entityTemplateName}\" not found.");
            }
            return null;
        }

        public static ValuesDictionary FindValuesDictionaryForComponent(ValuesDictionary entityVd, Type componentType) {
            GameDatabase database = GameDatabase;
            foreach (object value in entityVd.Values) {
                if (value is ValuesDictionary item && item.DatabaseObject?.Type == database.MemberComponentTemplateType) {
                    Type type = database.ResolveTemplateType(item.GetValue<string>("Class"), true, true);
                    if (componentType.IsAssignableFrom(type)) {
                        return item;
                    }
                }
            }
            return null;
        }

        [Obsolete]
        public static Entity CreateEntity(Project project, SpawnEntityData spawnEntityData, bool throwIfNotFound) {
            Entity entity = CreateEntity(project, spawnEntityData.TemplateName, throwIfNotFound);
            if (entity != null) {
                if (spawnEntityData.EntityId != 0) {
                    entity.Id = spawnEntityData.EntityId;
                }
                else {
                    entity.Id = 0;
                }
            }
            return entity;
        }

        public static Entity CreateEntity(Project project, string entityTemplateName, bool throwIfNotFound) =>
            CreateEntity(project, entityTemplateName, null, throwIfNotFound);

        public static Entity CreateEntity(Project project, string entityTemplateName, ValuesDictionary overrides, bool throwIfNotFound) {
            GameDatabase database = project.GameDatabase;
            DatabaseObject template = database.FindEntityTemplate(entityTemplateName, false);
            if (template == null) {
                if (throwIfNotFound) {
                    throw new InvalidOperationException($"EntityTemplate \"{entityTemplateName}\" not found.");
                }
                return null;
            }
            ValuesDictionary valuesDictionary = database.CreateEntityTemplateValues(template);
            if (overrides != null) {
                valuesDictionary.ApplyOverrides(overrides);
            }
            return project.CreateEntity(valuesDictionary);
        }

        sealed record DatabasePublication(
            GameDatabase Database,
            FrozenDictionary<string, ValuesDictionary> Previews,
            IReadOnlyList<ValuesDictionary> OrderedPreviews
        );
    }
}
