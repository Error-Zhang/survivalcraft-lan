using System.Globalization;
using Game;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

public class PlayerStartLoadoutsTest {
    [Theory]
    [InlineData(421, 422)]
    [InlineData(3521, 4095)]
    public void EncodesItemsUsingTheWorldBlockIds(int clothingBlockId, int toolBlockId) {
        const string yaml = """
            Outfits:
              Male:
                Default:
                  Torso:
                    fixture_shirt: 7
              Female:
                Default: {}
            Inventory:
              0:
                Block: fixture_tool
                Count: 2
            """;
        PlayerStartLoadouts loadouts = new(yaml, clothingBlockId, new Dictionary<string, int> { ["fixture_shirt"] = 2 },
            id => id == "fixture_tool" ? toolBlockId : 0);

        ValuesDictionary clothes = loadouts.CreateClothes(PlayerClass.Male, null, respawn: false);
        long shirt = long.Parse(clothes.GetValue<string>("Torso"), CultureInfo.InvariantCulture);
        Assert.Equal(clothingBlockId, Terrain.ExtractContents(shirt));
        Assert.Equal(2, ClothingBlock.GetClothingIndex(Terrain.ExtractData(shirt)));
        Assert.Equal(7, ClothingBlock.GetClothingColor(Terrain.ExtractData(shirt)));

        ValuesDictionary slot = loadouts.CreateInventory(GameMode.Survival, respawn: false).GetValue<ValuesDictionary>("Slot0");
        Assert.Equal(Terrain.MakeBlockValue(toolBlockId), slot.GetValue<long>("Contents"));
        Assert.Equal(2, slot.GetValue<int>("Count"));
    }
}
