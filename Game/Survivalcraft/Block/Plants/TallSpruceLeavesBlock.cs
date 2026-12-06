using Engine;
namespace Game {
    [BlockId("tall_spruce_leaves")]
    public class TallSpruceLeavesBlock : EvergreenLeavesBlock {
        public override Color GetLeavesBlockColor(long value, Terrain terrain, int x, int y, int z) =>
            BlockColorsMap.TallSpruceLeaves.Lookup(terrain, x, y, z);

        public override Color GetLeavesItemColor(long value, DrawBlockEnvironmentData environmentData) =>
            BlockColorsMap.TallSpruceLeaves.Lookup(environmentData);
    }
}