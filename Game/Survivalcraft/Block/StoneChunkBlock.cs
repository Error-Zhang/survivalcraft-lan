using Engine;

namespace Game {
    [BlockId("stone_chunk")]
    public class StoneChunkBlock : ChunkBlock {
        public static int Index = 79;

        public StoneChunkBlock() : base(
            Matrix.CreateScale(0.75f) * Matrix.CreateRotationX(0f) * Matrix.CreateRotationZ(1f),
            Matrix.CreateScale(0.75f),
            new Color(255, 255, 255),
            true
        ) { }
    }
}