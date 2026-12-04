using Engine;

namespace Game {
    [BlockId("gunpowder")]
    public class GunpowderBlock : ChunkBlock {
        public static int Index = 109;

        public GunpowderBlock() : base(
            Matrix.CreateScale(0.75f) * Matrix.CreateRotationX(4f) * Matrix.CreateRotationZ(3f),
            Matrix.Identity,
            new Color(255, 255, 255),
            false
        ) { }
    }
}