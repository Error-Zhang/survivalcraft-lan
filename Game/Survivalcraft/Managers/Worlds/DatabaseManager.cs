using System.Reflection;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    public static class DatabaseManager {
        public static GameDatabase m_gameDatabase;

        public static Dictionary<string, ValuesDictionary> m_valueDictionaries = [];

        public static GameDatabase GameDatabase {
            get {
                return System.Threading.Volatile.Read(ref m_gameDatabase)
                    ?? throw new InvalidOperationException("Database not loaded.");
            }
        }

        public static ICollection<ValuesDictionary> EntitiesValuesDictionaries => m_valueDictionaries.Values;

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
            m_valueDictionaries = entityValues;
            System.Threading.Volatile.Write(ref m_gameDatabase, gameDatabase);
        }

        public static ValuesDictionary FindEntityValuesDictionary(string entityTemplateName, bool throwIfNotFound) {
            if (!m_valueDictionaries.TryGetValue(entityTemplateName, out ValuesDictionary value) && throwIfNotFound) {
                throw new InvalidOperationException($"EntityTemplate \"{entityTemplateName}\" not found.");
            }
            return value;
        }

        public static ValuesDictionary FindValuesDictionaryForComponent(ValuesDictionary entityVd, Type componentType) {
            foreach (ValuesDictionary item in entityVd.Values.OfType<ValuesDictionary>()) {
                if (item.DatabaseObject.Type == GameDatabase.MemberComponentTemplateType) {
                    Type type = GameDatabase.ResolveTemplateType(item.GetValue<string>("Class"), true, true);
                    if (componentType.GetTypeInfo().IsAssignableFrom(type.GetTypeInfo())) {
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
            DatabaseObject template = database.Database.FindDatabaseObject(entityTemplateName, database.EntityTemplateType, false);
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
    }
}
