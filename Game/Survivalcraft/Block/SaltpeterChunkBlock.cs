using Engine;

namespace Game {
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