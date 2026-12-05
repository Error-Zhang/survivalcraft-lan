namespace Game {
    public class PaintedCubeBlock : CubeBlock, IPaintableBlock {
        public int m_coloredTextureSlot {
            get => Painting.FallbackTextureSlot;
            set => Painting.FallbackTextureSlot = value;
        }

        protected internal PaintedCubeBlock() : this(-1) { }

        public PaintedCubeBlock(int coloredTextureSlot) : this(coloredTextureSlot, 1) { }

        internal PaintedCubeBlock(int coloredTextureSlot, int paintStateVersion) {
            Painting = new CubePaint(paintStateVersion) { FallbackTextureSlot = coloredTextureSlot };
        }

        public int? GetPaintColor(int value) => Painting.GetPaintColor(value);

        public int Paint(SubsystemTerrain terrain, int value, int? color) => Painting.Paint(terrain, value, color);

        public static bool IsColored(int data) => GetColor(data).HasValue;

        public static int? GetColor(int data) => PaintStateCodec.ReadColor(data);

        public static int SetColor(int data, int? color) => PaintStateCodec.WriteColor(data, color, 1);
    }
}
