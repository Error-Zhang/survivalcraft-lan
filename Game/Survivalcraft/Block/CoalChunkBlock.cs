using Engine;

namespace Game {
    [BlockId("coal_chunk")]
    public class CoalChunkBlock : ChunkBlock {
        public static int Index = 22;

        public CoalChunkBlock() : base(
            Matrix.CreateRotationX(1f) * Matrix.CreateRotationZ(2f),
            Matrix.Identity,
            new Color(255, 255, 255),
            false
        ) { }
    }
}