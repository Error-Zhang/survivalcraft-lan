using Engine;
namespace Game {
    [BlockId("mimosa_leaves")]
    public class MimosaLeavesBlock : DeciduousLeavesBlock {
        public MimosaLeavesBlock() : base(
            0f,
            0.25f,
            0.54f,
            0.85f,
            BlockColorsMap.MimosaLeaves,
            new Color(192, 100, 0),
            new Color(192, 150, 0),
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