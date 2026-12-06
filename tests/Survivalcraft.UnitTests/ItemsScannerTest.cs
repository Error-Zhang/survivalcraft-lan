using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ItemsScannerTest {
    static readonly long Fresh = Terrain.MakeBlockValue(4095, 0, 1 << 17);
    static readonly long Spoiled = Terrain.MakeBlockValue(4094, 0, 1 << 17);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StaleInventoryScanDoesNotReplaceCurrentItems(bool changeValue) {
        SubsystemItemsScanner scanner = new();
        TestInventory inventory = CreateInventory();
        ScannedItemData scanned = ScanSlot(scanner, inventory);
        if (changeValue) {
            inventory.m_slots[0].Value = Spoiled;
        }
        else {
            inventory.m_slots[0].Count = 4;
        }

        Assert.False(scanner.TryModifyItem(scanned, 0));
        Assert.Equal(changeValue ? Spoiled : Fresh, inventory.GetSlotValue(0));
        Assert.Equal(changeValue ? 3 : 4, inventory.GetSlotCount(0));
    }

    [Fact]
    public void ReplacementPreservesCountAndEmptyResultClearsSlot() {
        SubsystemItemsScanner scanner = new();
        TestInventory inventory = CreateInventory();

        Assert.True(scanner.TryModifyItem(ScanSlot(scanner, inventory), Spoiled));
        Assert.Equal(Spoiled, inventory.GetSlotValue(0));
        Assert.Equal(3, inventory.GetSlotCount(0));

        Assert.True(scanner.TryModifyItem(ScanSlot(scanner, inventory), 0));
        Assert.Equal(0, inventory.GetSlotValue(0));
        Assert.Equal(0, inventory.GetSlotCount(0));
    }

    [Fact]
    public void PartialRemovalRestoresOriginalItemsWithoutAddingReplacement() {
        SubsystemItemsScanner scanner = new();
        TestInventory inventory = CreateInventory();
        inventory.MaxRemovable = 1;

        Assert.False(scanner.TryModifyItem(ScanSlot(scanner, inventory), Spoiled));
        Assert.Equal(Fresh, inventory.GetSlotValue(0));
        Assert.Equal(3, inventory.GetSlotCount(0));
    }

    [Fact]
    public void StaleDropCountDoesNotRemoveRemainingItems() {
        SubsystemItemsScanner scanner = new();
        Pickable pickable = new() { Value = Fresh, Count = 1 };
        ScannedItemData scanned = new() { Container = pickable, Value = Fresh, Count = 2 };

        Assert.False(scanner.TryModifyItem(scanned, 0));
        Assert.False(pickable.ToRemove);

        scanned.Count = 1;
        Assert.True(scanner.TryModifyItem(scanned, 0));
        Assert.True(pickable.ToRemove);
    }

    [Fact]
    public void EmptyResultDoesNotConsumeIngredientsFromCraftingPreview() {
        SubsystemItemsScanner scanner = new();
        PreviewCraftingTable table = new() {
            m_slots = [new(), new(), new(), new(), new() { Value = Fresh, Count = 3 }, new()]
        };
        List<ScannedItemData> scanned = [];
        scanner.ScanInventory(table, scanned);

        Assert.False(scanner.TryModifyItem(Assert.Single(scanned), 0));
        Assert.Equal(3, table.GetSlotCount(table.ResultSlotIndex));
    }

    static TestInventory CreateInventory() => new() { m_slots = [new() { Value = Fresh, Count = 3 }] };

    static ScannedItemData ScanSlot(SubsystemItemsScanner scanner, TestInventory inventory) {
        List<ScannedItemData> scanned = [];
        scanner.ScanInventory(inventory, scanned);
        return Assert.Single(scanned);
    }

    sealed class TestInventory : ComponentInventoryBase {
        public int MaxRemovable { get; set; } = int.MaxValue;

        public override int GetSlotCapacity(int slotIndex, long value) => value == 0 ? 0 : 64;

        public override int RemoveSlotItems(int slotIndex, int count) => base.RemoveSlotItems(slotIndex, Math.Min(count, MaxRemovable));

        public override void OnSlotChange(int slotIndex) { }
    }

    sealed class PreviewCraftingTable : ComponentCraftingTable {
        public override int RemoveSlotItems(int slotIndex, int count) => throw new InvalidOperationException();
    }
}
