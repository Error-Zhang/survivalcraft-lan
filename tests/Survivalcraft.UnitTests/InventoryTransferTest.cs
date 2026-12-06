using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class InventoryTransferTest {
    static readonly long s_first = Terrain.MakeBlockValue(4095, 0, 1 << 17);
    static readonly long s_second = Terrain.MakeBlockValue(4094, 0, 1 << 17);

    [Fact]
    public void MoveUsesFreeCapacityAndRefusesTheSameSlot() {
        TestInventory source = MakeInventory(s_first, 7);
        TestInventory target = MakeInventory(s_first, 9);

        Assert.False(InventoryTransfer.Move(source, 0, source, 0, 5));
        Assert.Equal(0, source.Changes);
        Assert.True(InventoryTransfer.Move(source, 0, target, 0, 5));
        Assert.Equal(6, source.GetSlotCount(0));
        Assert.Equal(10, target.GetSlotCount(0));
        Assert.Equal(s_first, target.GetSlotValue(0));
    }

    [Fact]
    public void MoveRestoresItemsWhenTargetRejectsInsertion() {
        TestInventory source = MakeInventory(s_first, 7);
        TestInventory target = MakeInventory(0, 0);
        target.RejectInsertions = true;

        Assert.False(InventoryTransfer.Move(source, 0, target, 0, 5));
        Assert.Equal(s_first, source.GetSlotValue(0));
        Assert.Equal(7, source.GetSlotCount(0));
        Assert.Equal(0, target.GetSlotCount(0));
    }

    [Fact]
    public void ProcessReturnsOnlyTheRemovedItemsWithoutDebitingAgain() {
        TestInventory source = MakeInventory(s_first, 8);
        TestInventory processor = MakeInventory(s_second, 1);

        Assert.True(InventoryTransfer.Process(source, 0, processor, 0, 6, 2));
        Assert.Same(source, processor.ProcessedSource);
        Assert.Equal(2, processor.ProcessedCount);
        Assert.Equal(8, source.GetSlotCount(0));
        Assert.Equal(s_first, source.GetSlotValue(0));
        Assert.Equal(2, source.Changes);
    }

    [Fact]
    public void SwapRestoresTargetAndSourceOnPartialSourceRemoval() {
        TestInventory source = MakeInventory(s_first, 8);
        TestInventory target = MakeInventory(s_second, 6);
        source.RemovalLimit = 3;

        Assert.False(InventoryTransfer.Swap(source, 0, target, 0, 8));
        Assert.Equal(s_first, source.GetSlotValue(0));
        Assert.Equal(8, source.GetSlotCount(0));
        Assert.Equal(s_second, target.GetSlotValue(0));
        Assert.Equal(6, target.GetSlotCount(0));
    }

    [Fact]
    public void MoveAndSwapCannotStoreItemsInTheCreativeCatalog() {
        TestInventory source = MakeInventory(s_first, 8);
        ComponentCreativeInventory creative = new() { OpenSlotsCount = 1, m_slots = [0, s_second] };

        Assert.False(InventoryTransfer.Move(source, 0, creative, 1, 8));
        Assert.False(InventoryTransfer.Swap(source, 0, creative, 1, 8));
        Assert.Equal(8, source.GetSlotCount(0));
        Assert.Equal(0, source.Changes);
        Assert.Equal(s_second, creative.GetSlotValue(1));
    }

    static TestInventory MakeInventory(long value, int count) => new() { m_slots = [new() { Value = value, Count = count }] };

    sealed class TestInventory : ComponentInventoryBase {
        public int Changes { get; private set; }
        public int RemovalLimit { get; set; } = int.MaxValue;
        public bool RejectInsertions { get; set; }
        public IInventory ProcessedSource { get; private set; }
        public int ProcessedCount { get; private set; }

        public override int GetSlotCapacity(int slotIndex, long value) => 10;

        public override void AddSlotItems(int slotIndex, long value, int count) {
            if (!RejectInsertions) {
                base.AddSlotItems(slotIndex, value, count);
            }
        }

        public override int RemoveSlotItems(int slotIndex, int count) => base.RemoveSlotItems(slotIndex, Math.Min(count, RemovalLimit));

        public override void OnSlotChange(int slotIndex) => Changes++;

        public override void ProcessSlotItems(IInventory sourceInventory, int sourceSlotIndex, int slotIndex, long value,
            int count, int processCount, out long processedValue, out int processedCount) {
            ProcessedSource = sourceInventory;
            ProcessedCount = processCount;
            processedValue = value;
            processedCount = count;
        }
    }
}
