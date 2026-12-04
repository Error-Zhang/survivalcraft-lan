using Engine;

namespace Game {
    [BlockId("malachite_chunk")]
    public class MalachiteChunkBlock : ChunkBlock {
        public static int Index = 43;

        public MalachiteChunkBlock() : base(
            Matrix.CreateRotationX(2f) * Matrix.CreateRotationZ(3f),
            Matrix.Identity,
            new Color(255, 255, 255),
            false
        ) { }
    }
}