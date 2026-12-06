namespace Game {
    public class PaintedCubeBlock : CubeBlock, IPaintableBlock {
        public int m_coloredTextureSlot {
            get => Painting.FallbackTextureSlot;
            set => Painting.FallbackTextureSlot = value;
        }

        protected internal PaintedCubeBlock() : this(-1) { }

        public PaintedCubeBlock(int coloredTextureSlot) {
            Painting = new CubePaint { FallbackTextureSlot = coloredTextureSlot };
        }

        public int? GetPaintColor(long value) => Painting.GetPaintColor(value);

        public long Paint(SubsystemTerrain terrain, long value, int? color) => Painting.Paint(terrain, value, color);

        public static bool IsColored(int data) => GetColor(data).HasValue;

        public static int? GetColor(int data) => PaintStateCodec.ReadColor(data);

        public static int SetColor(int data, int? color) => PaintStateCodec.WriteColor(data, color);
    }
}
