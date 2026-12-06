using Engine;

namespace Game {
    public static class InventoryTransfer {
        public static bool Move(IInventory source, int sourceSlot, IInventory target, int targetSlot, int requestedCount) {
            if (!CanTransfer(source, sourceSlot, target, targetSlot, requestedCount) || !CanStore(target, targetSlot)) {
                return false;
            }

            long value = source.GetSlotValue(sourceSlot);
            int targetCount = target.GetSlotCount(targetSlot);
            if (value == 0 || (targetCount != 0 && target.GetSlotValue(targetSlot) != value)) {
                return false;
            }

            int count = MathUtils.Min(requestedCount, source.GetSlotCount(sourceSlot), target.GetSlotCapacity(targetSlot, value) - targetCount);
            if (count <= 0) {
                return false;
            }

            int moved = source.RemoveSlotItems(sourceSlot, count);
            if (moved <= 0) {
                return false;
            }
            int accepted = StoreItems(target, targetSlot, value, moved);
            if (accepted < moved && CanStore(source, sourceSlot)) {
                source.AddSlotItems(sourceSlot, value, moved - accepted);
            }
            return accepted > 0;
        }

        public static bool Process(IInventory source, int sourceSlot, IInventory target, int targetSlot, int requestedCount, int processCapacity) {
            if (!CanTransfer(source, sourceSlot, target, targetSlot, requestedCount) || processCapacity <= 0) {
                return false;
            }
            long value = source.GetSlotValue(sourceSlot);
            int count = Math.Min(requestedCount, source.GetSlotCount(sourceSlot));
            if (value == 0 || count <= 0) {
                return false;
            }

            int removed = source.RemoveSlotItems(sourceSlot, Math.Min(count, processCapacity));
            if (removed <= 0) {
                return false;
            }
            target.ProcessSlotItems(source, sourceSlot, targetSlot, value, count, removed, out long returnedValue, out int returnedCount);
            if (returnedValue == 0 || returnedCount <= 0 || !CanStore(source, sourceSlot)) {
                return true;
            }

            // 参与处理的物品已扣除，可合并的余料直接归还。
            if (returnedValue == value) {
                returnedCount = Math.Min(returnedCount, removed);
            }
            int remaining = source.GetSlotCount(sourceSlot);
            if (remaining == 0 || source.GetSlotValue(sourceSlot) == returnedValue) {
                int matches = Math.Min(source.GetSlotCapacity(sourceSlot, returnedValue) - remaining, returnedCount);
                if (matches > 0) {
                    source.AddSlotItems(sourceSlot, returnedValue, matches);
                }
            }
            else {
                Log.Warning($"格子 {sourceSlot} 中的物品与处理结果 {returnedValue} 不可堆叠。");
            }
            return true;
        }

        public static bool Swap(IInventory source, int sourceSlot, IInventory target, int targetSlot, int requestedCount) {
            if (!CanTransfer(source, sourceSlot, target, targetSlot, requestedCount)
                || !CanStore(source, sourceSlot) || !CanStore(target, targetSlot)) {
                return false;
            }

            long sourceValue = source.GetSlotValue(sourceSlot);
            long targetValue = target.GetSlotValue(targetSlot);
            int sourceCount = source.GetSlotCount(sourceSlot);
            int targetCount = target.GetSlotCount(targetSlot);
            if (sourceValue == 0 || targetValue == 0 || sourceCount != requestedCount || targetCount <= 0
                || target.GetSlotCapacity(targetSlot, sourceValue) < sourceCount
                || source.GetSlotCapacity(sourceSlot, targetValue) < targetCount) {
                return false;
            }

            int targetRemoved = target.RemoveSlotItems(targetSlot, targetCount);
            if (targetRemoved <= 0 || target.GetSlotCount(targetSlot) != 0) {
                if (targetRemoved > 0) {
                    target.AddSlotItems(targetSlot, targetValue, targetRemoved);
                }
                return false;
            }
            int sourceRemoved = source.RemoveSlotItems(sourceSlot, sourceCount);
            if (sourceRemoved <= 0 || source.GetSlotCount(sourceSlot) != 0) {
                if (sourceRemoved > 0) {
                    source.AddSlotItems(sourceSlot, sourceValue, sourceRemoved);
                }
                target.AddSlotItems(targetSlot, targetValue, targetRemoved);
                return false;
            }

            target.AddSlotItems(targetSlot, sourceValue, sourceRemoved);
            source.AddSlotItems(sourceSlot, targetValue, targetRemoved);
            return true;
        }

        static bool CanTransfer(IInventory source, int sourceSlot, IInventory target, int targetSlot, int count) =>
            count > 0 && source != null && target != null
            && (uint)sourceSlot < (uint)source.SlotsCount && (uint)targetSlot < (uint)target.SlotsCount
            && (!ReferenceEquals(source, target) || sourceSlot != targetSlot);

        static int StoreItems(IInventory inventory, int slot, long value, int count) {
            int previous = inventory.GetSlotCount(slot);
            inventory.AddSlotItems(slot, value, count);
            if (inventory.GetSlotValue(slot) != value) {
                return 0;
            }
            // 创造背包用固定数量显示已经存放的物品。
            return inventory is ComponentCreativeInventory ? count : Math.Clamp(inventory.GetSlotCount(slot) - previous, 0, count);
        }

        static bool CanStore(IInventory inventory, int slot) => inventory switch {
            ComponentCreativeInventory creative => slot < creative.OpenSlotsCount,
            ComponentFurnitureInventory => false,
            _ => true
        };
    }
}
