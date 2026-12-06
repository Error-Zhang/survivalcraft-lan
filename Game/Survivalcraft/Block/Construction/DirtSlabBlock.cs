namespace Game {
    [BlockId("dirt_slab")]
    public class DirtSlabBlock : SlabBlock {
        public DirtSlabBlock() : base(2) { }

        public override long Paint(SubsystemTerrain terrain, long value, int? color) => value;

        public override int? GetPaintColor(long value) => null;

        public override IEnumerable<long> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetColor(0, null));
        }
    }
}