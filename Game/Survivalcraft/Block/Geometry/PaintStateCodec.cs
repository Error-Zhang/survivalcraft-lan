namespace Game {
    internal static class PaintStateCodec {
        const int PaintMask = 31;

        public static int? ReadColor(int data) => (data & 1) != 0 ? (data >> 1) & 15 : null;

        public static int WriteColor(int data, int? color) =>
            (data & ~PaintMask) | (color is int paletteIndex ? 1 | ((paletteIndex & 15) << 1) : 0);
    }
}
