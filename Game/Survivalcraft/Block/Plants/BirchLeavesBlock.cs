using Engine;
namespace Game {
    [BlockId("birch_leaves")]
    public class BirchLeavesBlock : DeciduousLeavesBlock {
        public BirchLeavesBlock() : base(
            0.95f,
            0.1f,
            0.5f,
            0.83f,
            BlockColorsMap.BirchLeaves,
            new Color(220, 170, 30),
            new Color(255, 230, 70),
            1.25f
        ) { }

        public override int GetFaceTextureSlot(int face, long value) {
            Season season = GetSeason(Terrain.ExtractData(value));
            if (season == Season.Winter) {
                return Textures.GetVariantSlot(nameof(Season.Winter));
            }
            return base.GetFaceTextureSlot(face, value);
        }
    }
}