using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class ClothingCapabilityTest {
    [Fact]
    public void OnlyKnownClothingValuesCanBeWornInLayerOrder() {
        const int clothingIndex = 341;
        const int otherIndex = 342;
        const int innerId = 4;
        const int outerId = 521;
        const int missingId = 522;
        ClothingSlot slot = new();
        ClothingData inner = new() { Index = innerId, Slot = slot, Layer = 1 };
        ClothingData outer = new() { Index = outerId, Slot = slot, Layer = 2 };
        ClothingBlock clothing = new() {
            m_clothingData = { [innerId] = inner, [outerId] = outer }
        };
        int innerValue = ClothingValue(innerId);
        int outerValue = clothing.SetDamage(ClothingValue(outerId), 3);
        int missingValue = ClothingValue(missingId);
        int otherValue = Terrain.ReplaceContents(outerValue, otherIndex);
        ComponentClothing component = new() { m_clothes = { [slot] = [innerValue] } };

        Block existingClothing = BlocksManager.Blocks[clothingIndex];
        Block existingOther = BlocksManager.Blocks[otherIndex];
        try {
            BlocksManager.Blocks[clothingIndex] = clothing;
            BlocksManager.Blocks[otherIndex] = new CubeBlock();

            Assert.Same(outer, ClothingData.FromBlockValue(outerValue));
            Assert.True(component.CanWearClothing(outerValue));
            Assert.False(component.CanWearClothing(innerValue));
            Assert.False(component.CanWearClothing(missingValue));
            Assert.False(component.CanWearClothing(otherValue));
        }
        finally {
            BlocksManager.Blocks[clothingIndex] = existingClothing;
            BlocksManager.Blocks[otherIndex] = existingOther;
        }

        static int ClothingValue(int id) => Terrain.MakeBlockValue(clothingIndex, 0, ClothingBlock.SetClothingIndex(0, id));
    }
}
