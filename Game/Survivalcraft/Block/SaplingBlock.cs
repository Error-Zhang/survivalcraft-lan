namespace Game {
    [BlockId("sapling")]
    public class SaplingBlock : CrossBlock {
        public static int Index = 119;

        public override int GetFaceTextureSlot(int face, int value) {
            string variant = Terrain.ExtractData(value) switch {
                1 => "Birch",
                2 => "Spruce",
                3 => "TallSpruce",
                4 => "Mimosa",
                5 => "Poplar",
                _ => "Oak"
            };
            return GetVariantTextureSlot(variant);
        }

        public override IEnumerable<int> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(119, 0, 0);
            yield return Terrain.MakeBlockValue(119, 0, 1);
            yield return Terrain.MakeBlockValue(119, 0, 2);
            yield return Terrain.MakeBlockValue(119, 0, 3);
            yield return Terrain.MakeBlockValue(119, 0, 4);
            yield return Terrain.MakeBlockValue(119, 0, 5);
        }
    }
}