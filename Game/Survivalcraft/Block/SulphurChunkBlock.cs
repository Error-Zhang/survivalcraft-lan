using Engine;

namespace Game {
    [BlockId("sulphur_chunk")]
    public class SulphurChunkBlock : ChunkBlock {
        public static int Index = 103;

        public SulphurChunkBlock() : base(
            Matrix.CreateRotationX(2f) * Matrix.CreateRotationZ(1f),
            Matrix.Identity,
            new Color(255, 255, 140),
            true
        ) { }
    }
}