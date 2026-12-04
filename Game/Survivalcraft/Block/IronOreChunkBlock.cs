using Engine;

namespace Game {
    [BlockId("iron_ore_chunk")]
    public class IronOreChunkBlock : ChunkBlock {
        public static int Index = 249;

        public IronOreChunkBlock() : base(
            Matrix.CreateRotationX(0f) * Matrix.CreateRotationZ(2f),
            Matrix.Identity,
            new Color(136, 74, 36),
            false
        ) { }
    }
}