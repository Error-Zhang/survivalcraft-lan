namespace Game {
    [BlockId("dirt_stairs")]
    public class DirtStairsBlock : StairsBlock {
        public override int Paint(SubsystemTerrain terrain, int value, int? color) => value;

        public override int? GetPaintColor(int value) => null;

        public override IEnumerable<int> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetColor(0, null));
        }
    }
}