using Engine;
namespace Game {
    [BlockId("poplar_leaves")]
    public class PoplarLeavesBlock : DeciduousLeavesBlock {
        public PoplarLeavesBlock() : base(
            0.97f,
            0.17f,
            0.52f,
            0.84f,
            BlockColorsMap.PoplarLeaves,
            new Color(220, 130, 20),
            new Color(255, 190, 60),
            1.5f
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