using Engine;
namespace Game {
    [BlockId("oak_leaves")]
    public class OakLeavesBlock : DeciduousLeavesBlock {
        public OakLeavesBlock() : base(
            0f,
            0.25f,
            0.54f,
            0.85f,
            BlockColorsMap.OakLeaves,
            new Color(230, 80, 0),
            new Color(255, 130, 20),
            2f
        ) { }

        public override int GetFaceTextureSlot(int face, long value) {
            return GetSeason(Terrain.ExtractData(value)) switch {
                Season.Winter => Textures.GetVariantSlot(nameof(Season.Winter)),
                Season.Spring => Textures.GetVariantSlot(nameof(Season.Spring)),
                _ => base.GetFaceTextureSlot(face, value)
            };
        }
    }
}