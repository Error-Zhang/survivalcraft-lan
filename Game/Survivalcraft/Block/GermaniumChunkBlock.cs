using Engine;

namespace Game {
    [BlockId("germanium_chunk")]
    public class GermaniumChunkBlock : ChunkBlock {
        public static int Index = 149;

        public GermaniumChunkBlock() : base(
            Matrix.CreateRotationX(3f) * Matrix.CreateRotationZ(2f),
            Matrix.Identity,
            new Color(255, 255, 255),
            false
        ) { }
    }
}