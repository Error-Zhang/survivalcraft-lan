using System.Xml.Linq;
using Engine.Voxels;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class InventoryAcquisitionTest {
    [Fact]
    public void AcquisitionFillsMatchingStackBeforeEmptyVisibleSlots() {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((4095, new SmallStackBlock()));
        long value = Terrain.MakeBlockValue(4095, 0, 1 << 17);
        ComponentInventory inventory = new() { m_visibleSlotsCount = 1 };
        for (int index = 0; index <= ComponentInventory.ShortInventorySlotsCount; index++) {
            inventory.m_slots.Add(new ComponentInventoryBase.Slot());
        }
        inventory.m_slots[10].Value = value;
        inventory.m_slots[10].Count = 8;

        int remaining = ComponentInventoryBase.AcquireItems(inventory, value, 15);

        Assert.Equal(3, remaining);
        Assert.Equal(value, inventory.GetSlotValue(0));
        Assert.Equal(10, inventory.GetSlotCount(0));
        Assert.Equal(10, inventory.GetSlotCount(10));
        Assert.All(inventory.m_slots.Skip(1).Take(9), slot => Assert.Equal(0, slot.Count));
    }

    [Fact]
    public void AcquisitionKeepsUnacceptedItems() {
        const long value = 2;
        RejectingInventory inventory = new() { m_slots = [new()] };

        Assert.Equal(8, ComponentInventoryBase.AcquireItems(inventory, value, 8));
        Assert.Equal(1, inventory.Attempts);
        Assert.Equal(0, inventory.GetSlotCount(0));
    }

    [Fact]
    public void CreativeCatalogDoesNotAcceptAcquiredItems() {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((2, new CubeBlock()));
        ComponentCreativeInventory inventory = new() {
            OpenSlotsCount = 10,
            m_slots = [1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 2]
        };

        Assert.Equal(-1, ComponentInventoryBase.FindAcquireSlotForItem(inventory, 2));
        Assert.Equal(1, ComponentInventoryBase.AcquireItems(inventory, 2, 1));

        inventory.m_slots[0] = 0;
        Assert.Equal(0, ComponentInventoryBase.AcquireItems(inventory, 2, 1));
        Assert.Equal(2, inventory.GetSlotValue(0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SavedSlotContentsKeepTheirInt64Type(bool messagePack) {
        long fullValue = Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);
        const long smallValue = 2;
        ComponentInventory source = new() {
            m_slots = [new() { Value = fullValue, Count = 5 }, new() { Value = smallValue, Count = 3 }]
        };
        ValuesDictionary saved = new();
        source.Save(saved, null);

        ValuesDictionary loaded = new() { { "SlotsCount", 2 } };
        if (messagePack) {
            loaded.ApplyOverridesUseMessagePack(saved.ToMessagePack());
        }
        else {
            XElement xml = new("Values");
            saved.Save(xml);
            loaded.ApplyOverrides(xml);
        }

        using BlockRegistryFixture.TestProject project = new(BlockRegistrySnapshot.Empty);
        project.RegisterSubsystem(new SubsystemInventories());
        ComponentInventory restored = new() { m_entity = new Entity { m_project = project } };
        restored.Load(loaded, null);

        Assert.Equal(fullValue, restored.GetSlotValue(0));
        Assert.Equal(5, restored.GetSlotCount(0));
        Assert.Equal(smallValue, restored.GetSlotValue(1));
        Assert.Equal(3, restored.GetSlotCount(1));
    }

    sealed class SmallStackBlock : CubeBlock {
        public override int GetMaxStacking(long value) => 10;
    }

    sealed class RejectingInventory : ComponentInventoryBase {
        public int Attempts { get; private set; }

        public override int GetSlotCapacity(int slotIndex, long value) => 10;

        public override void AddSlotItems(int slotIndex, long value, int count) => Attempts++;
    }
}
