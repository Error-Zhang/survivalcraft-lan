namespace Game {
    [BlockId("sapling")]
    public class SaplingBlock : CrossBlock {
        public override int GetFaceTextureSlot(int face, long value) {
            string variant = Terrain.ExtractData(value) switch {
                1 => "Birch",
                2 => "Spruce",
                3 => "TallSpruce",
                4 => "Mimosa",
                5 => "Poplar",
                _ => "Oak"
            };
            return Textures.GetVariantSlot(variant);
        }

        public override IEnumerable<long> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 0);
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 1);
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 2);
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 3);
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 4);
            yield return Terrain.MakeBlockValue(BuiltInBlocks.Sapling, 0, 5);
        }
    }
}