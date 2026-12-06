using Engine;
using Game;
using Game.Network;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Inventory transfer packets", DisableParallelization = true)]
public sealed class InventoryTransferPacketCollection { }

[Collection("Inventory transfer packets")]
public sealed class InventoryTransferPacketTest {
    [Fact]
    public void HostReturnsUnconsumedItemAndSynchronizesTheFullSourceStack() {
        Project previousProject = GameManager.m_project;
        Action<object> previousQueue = NetworkManager.QueueAction;
        Project project = new();
        SubsystemInventories inventories = new();
        project.RegisterSubsystem(inventories);
        List<InventorySyncPacket> syncPackets = [];
        try {
            GameManager.m_project = project;
            NetworkManager.QueueAction = packet => syncPackets.Add(Assert.IsType<InventorySyncPacket>(packet));
            long value = Terrain.MakeBlockValue(4095, 0, 1 << 17);
            TestInventory source = new(project) { Value = value, Count = 4 };
            TestInventory processor = new(project) { ProcessCapacity = 1 };
            inventories.RegisterInventory(source);
            inventories.RegisterInventory(processor);

            new DragDropItemPacket(source, 0, DragMode.SingleItem, processor, 0, true, 1).Handle(isServer: true);

            Assert.Equal(((IInventory)source, 0, 1, 1), processor.ProcessContext);
            Assert.Equal((value, 4), (source.Value, source.Count));
            Assert.Equal(2, syncPackets.Count);
            InventorySyncPacket sourceSync = Assert.Single(syncPackets, packet => packet.m_inventoryId == ((IInventory)source).Id);
            InventorySlot slot = Assert.Single(sourceSync.m_slots);
            Assert.Equal((value, 4), (slot.value, slot.count));
        }
        finally {
            NetworkManager.QueueAction = previousQueue;
            GameManager.m_project = previousProject;
            inventories.Dispose();
        }
    }

    sealed class TestInventory(Project project) : IInventory {
        public Project Project => project;
        public int SlotsCount => 1;
        public int VisibleSlotsCount { get; set; } = 1;
        public int ActiveSlotIndex { get; set; }
        public long Value { get; set; }
        public int Count { get; set; }
        public int ProcessCapacity { get; init; }
        public (IInventory Source, int SourceSlot, int Requested, int Removed) ProcessContext { get; private set; }

        public long GetSlotValue(int slotIndex) => Value;
        public int GetSlotCount(int slotIndex) => Count;
        public int GetSlotCapacity(int slotIndex, long value) => 40;
        public int GetSlotProcessCapacity(int slotIndex, long value) => ProcessCapacity;

        public void AddSlotItems(int slotIndex, long value, int count) {
            Value = value;
            Count += count;
        }

        public int RemoveSlotItems(int slotIndex, int count) {
            int removed = Math.Min(Count, count);
            Count -= removed;
            if (Count == 0) {
                Value = 0;
            }
            return removed;
        }

        public void ProcessSlotItems(int slotIndex, long value, int count, int processCount, out long processedValue, out int processedCount) =>
            throw new InvalidOperationException("The processor requires its source inventory.");

        public void ProcessSlotItems(IInventory sourceInventory, int sourceSlotIndex, int slotIndex, long value, int count, int processCount,
            out long processedValue, out int processedCount) {
            ProcessContext = (sourceInventory, sourceSlotIndex, count, processCount);
            processedValue = value;
            processedCount = processCount;
        }

        public void DropAllItems(Vector3 position) { }
    }
}
