using Engine;
namespace Game {
    [BlockId("spruce_leaves")]
    public class SpruceLeavesBlock : EvergreenLeavesBlock {
        public override Color GetLeavesBlockColor(long value, Terrain terrain, int x, int y, int z) =>
            BlockColorsMap.SpruceLeaves.Lookup(terrain, x, y, z);

        public override Color GetLeavesItemColor(long value, DrawBlockEnvironmentData environmentData) =>
            BlockColorsMap.SpruceLeaves.Lookup(environmentData);
    }
}