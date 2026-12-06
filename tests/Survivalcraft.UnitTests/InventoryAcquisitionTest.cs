using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class InventoryAcquisitionTest {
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
}
