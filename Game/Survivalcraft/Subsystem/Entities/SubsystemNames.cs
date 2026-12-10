using GameEntitySystem;

namespace Game {
    [SubsystemTemplate("Names")]
    public class SubsystemNames : Subsystem {
        readonly Dictionary<string, ComponentName> m_componentsByName = new(StringComparer.Ordinal);

        public int NamedEntityCount => m_componentsByName.Count;

        public Component FindComponentByName(string name, Type componentType, string componentName) =>
            FindEntityByName(name)?.FindComponent(componentType, componentName, false);

        public T FindComponentByName<T>(string name, string componentName) where T : Component {
            Entity entity = FindEntityByName(name);
            if (entity == null) {
                return null;
            }
            return entity.FindComponent<T>(componentName, false);
        }

        public Entity FindEntityByName(string name) {
            m_componentsByName.TryGetValue(name, out ComponentName value);
            return value?.Entity;
        }

        public static string GetEntityName(Entity entity) {
            ComponentName componentName = entity.FindComponent<ComponentName>();
            if (componentName != null) {
                return componentName.Name;
            }
            return string.Empty;
        }

        public override void OnEntityAdded(Entity entity) {
            foreach (ComponentName item in entity.FindComponents<ComponentName>()) {
                m_componentsByName.Add(item.Name, item);
            }
        }

        public override void OnEntityRemoved(Entity entity) {
            foreach (ComponentName item in entity.FindComponents<ComponentName>()) {
                m_componentsByName.Remove(item.Name);
            }
        }
    }
}
