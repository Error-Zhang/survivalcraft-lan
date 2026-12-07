using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("Chest")]
    public class ComponentChest : ComponentInventoryBase {
        ComponentBlockEntity m_componentBlockEntity;

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_componentBlockEntity = Entity.FindComponent<ComponentBlockEntity>();
            if (m_componentBlockEntity != null) {
                m_componentBlockEntity.m_inventoryToGatherPickable = this;
            }
        }
    }
}