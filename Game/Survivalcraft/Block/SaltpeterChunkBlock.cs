using Engine;

namespace Game {
    [BlockId("saltpeter_chunk")]
    public class SaltpeterChunkBlock : ChunkBlock {
        public static int Index = 102;

        public SaltpeterChunkBlock() : base(
            Matrix.CreateRotationX(1f) * Matrix.CreateRotationZ(0f),
            Matrix.Identity,
            new Color(255, 255, 255),
            false
        ) { }
    }
}