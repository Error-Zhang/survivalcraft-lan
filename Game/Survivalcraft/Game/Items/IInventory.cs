using Engine;
using GameEntitySystem;

namespace Game {
    public interface IInventory {
        Project Project { get; }

        int SlotsCount { get; }

        int VisibleSlotsCount { get; set; }

        int ActiveSlotIndex { get; set; }

        long GetSlotValue(int slotIndex);

        int GetSlotCount(int slotIndex);

        int GetSlotCapacity(int slotIndex, long value);

        int GetSlotProcessCapacity(int slotIndex, long value);

        void AddSlotItems(int slotIndex, long value, int count);

        void ProcessSlotItems(int slotIndex, long value, int count, int processCount, out long processedValue, out int processedCount);

        /// <returns>实际移除的数量</returns>
        int RemoveSlotItems(int slotIndex, int count);

        void DropAllItems(Vector3 position);

        int Id => Project?.FindSubsystem<SubsystemInventories>()?.GetOrCreateId(this) ?? 0;

        void SetSlotValue(int slotIndex, object obj) {
        }

        void OnSlotChange(int slotIndex) {
        }

        bool AddNetSlotItems(int slotIndex, long value, int count) {
            long oldValue = GetSlotValue(slotIndex);
            int oldCount = GetSlotCount(slotIndex);
            AddSlotItems(slotIndex, value, count);
            return oldValue != GetSlotValue(slotIndex) || oldCount != GetSlotCount(slotIndex);
        }

        void ProcessSlotItems(
            IInventory sourceInventory,
            int sourceSlotIndex,
            int slotIndex,
            long value,
            int count,
            int processCount,
            out long processedValue,
            out int processedCount
        ) {
            ProcessSlotItems(slotIndex, value, count, processCount, out processedValue, out processedCount);
        }

        int RemoveNetSlotItems(int slotIndex, int count) {
            return RemoveSlotItems(slotIndex, count);
        }

        void DropSlotItems(int slotIndex, Vector3 position, Vector3 velocity) {
            ComponentInventoryBase.DropSlotItems(this, slotIndex, position, velocity);
        }
    }
}
