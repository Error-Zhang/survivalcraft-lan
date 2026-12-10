using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [SubsystemTemplate("ItemsScanner")]
    public class SubsystemItemsScanner : Subsystem, IUpdateable {
        public const float m_automaticScanPeriod = 60f;

        public double m_nextAutomaticScanTime;

        readonly List<ScannedItemData> m_items = [];

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public virtual Action<ReadOnlyList<ScannedItemData>> ItemsScanned { get; set; }

        public ReadOnlyList<ScannedItemData> ScanItems() {
            m_items.Clear();
            foreach (Subsystem subsystem in Project.Subsystems) {
                // ReSharper disable SuspiciousTypeConversion.Global
                if (subsystem is IInventory inventory)
                // ReSharper restore SuspiciousTypeConversion.Global
                {
                    ScanInventory(inventory, m_items);
                }
            }
            foreach (Entity entity in Project.Entities) {
                foreach (Component component in entity.Components) {
                    if (component is IInventory inventory2) {
                        ScanInventory(inventory2, m_items);
                    }
                }
            }
            ScannedItemData item;
            foreach (Pickable pickable in Project.FindSubsystem<SubsystemPickables>(true).Pickables) {
                if (pickable.Count > 0
                    && pickable.Value != 0) {
                    List<ScannedItemData> items = m_items;
                    item = new ScannedItemData { Container = pickable, Value = pickable.Value, Count = pickable.Count };
                    items.Add(item);
                }
            }
            foreach (Projectile projectile in Project.FindSubsystem<SubsystemProjectiles>(true).Projectiles) {
                if (projectile.Value != 0) {
                    List<ScannedItemData> items2 = m_items;
                    item = new ScannedItemData { Container = projectile, Value = projectile.Value, Count = 1 };
                    items2.Add(item);
                }
            }
            foreach (IMovingBlockSet movingBlockSet in Project.FindSubsystem<SubsystemMovingBlocks>(true).MovingBlockSetEnumerable) {
                for (int i = 0; i < movingBlockSet.Blocks.Count; i++) {
                    List<ScannedItemData> items3 = m_items;
                    item = new ScannedItemData {
                        Container = movingBlockSet,
                        Value = movingBlockSet.Blocks[i].Value,
                        Count = 1,
                        IndexInContainer = i
                    };
                    items3.Add(item);
                }
            }
            return new ReadOnlyList<ScannedItemData>(m_items);
        }

        public bool TryModifyItem(ScannedItemData itemData, long newValue) {
            if (itemData.Container is IInventory inventory) {
                return TryModifyInventorySlot(inventory, itemData, newValue);
            }
            if (itemData.Container is WorldItem worldItem && !worldItem.ToRemove && worldItem.Value == itemData.Value
                && (worldItem is not Pickable pickable || pickable.Count == itemData.Count)) {
                if (newValue == 0) {
                    worldItem.ToRemove = true;
                }
                else {
                    worldItem.Value = newValue;
                }
                return true;
            }
            if (itemData.Container is IMovingBlockSet movingBlockSet
                && (uint)itemData.IndexInContainer < (uint)movingBlockSet.Blocks.Count) {
                MovingBlock movingBlock = movingBlockSet.Blocks[itemData.IndexInContainer];
                if (movingBlock.Value != itemData.Value) {
                    return false;
                }
                movingBlockSet.SetBlock(movingBlock.Offset, newValue);
                return true;
            }
            return false;
        }

        static bool TryModifyInventorySlot(IInventory inventory, ScannedItemData item, long newValue) {
            int slot = item.IndexInContainer;
            // 扫描后的回调可能已经移动或增减这一叠物品。
            if ((uint)slot >= (uint)inventory.SlotsCount || item.Count <= 0
                || inventory.GetSlotCount(slot) != item.Count || inventory.GetSlotValue(slot) != item.Value) {
                return false;
            }
            // 合成结果是预览，创造目录是模板。两者都不持有可替换的物品。
            if ((inventory is ComponentCraftingTable table && slot == table.ResultSlotIndex)
                || (inventory is ComponentCreativeInventory creative && slot >= creative.OpenSlotsCount)) {
                return false;
            }
            if (newValue == item.Value) {
                return true;
            }
            if (newValue != 0 && inventory.GetSlotCapacity(slot, newValue) < item.Count) {
                return false;
            }

            int removed = inventory.RemoveSlotItems(slot, item.Count);
            if (removed != item.Count && inventory.GetSlotCount(slot) != 0) {
                if (removed > 0) {
                    inventory.AddSlotItems(slot, item.Value, removed);
                }
                return false;
            }
            if (newValue != 0) {
                inventory.AddSlotItems(slot, newValue, item.Count);
            }
            return true;
        }

        public virtual void Update(float dt) {
            if (Time.FrameStartTime >= m_nextAutomaticScanTime) {
                m_nextAutomaticScanTime = Time.FrameStartTime + 60.0;
                ItemsScanned?.Invoke(ScanItems());
            }
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            m_nextAutomaticScanTime = Time.FrameStartTime + 60.0;
        }

        public void ScanInventory(IInventory inventory, List<ScannedItemData> items) {
            for (int i = 0; i < inventory.SlotsCount; i++) {
                int slotCount = inventory.GetSlotCount(i);
                if (slotCount > 0) {
                    long slotValue = inventory.GetSlotValue(i);
                    if (slotValue != 0) {
                        items.Add(new ScannedItemData { Container = inventory, IndexInContainer = i, Value = slotValue, Count = slotCount });
                    }
                }
            }
        }
    }
}
