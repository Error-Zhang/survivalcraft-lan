namespace Game {
    internal static class PaintStateCodec {
        const int Version2Marker = 1 << 16;
        const int PaintMask = 31;

        public static int? ReadColor(int data) {
            if ((data & Version2Marker) != 0) {
                return (data & 16) != 0 ? data & 15 : null;
            }
            return (data & 1) != 0 ? (data >> 1) & 15 : null;
        }

        public static int WriteColor(int data, int? color, int version) {
            int preserved = data & ~(PaintMask | Version2Marker);
            if (!color.HasValue) {
                return preserved;
            }
            int paletteIndex = color.Value & 15;
            return version == 2 ? preserved | Version2Marker | 16 | paletteIndex : preserved | 1 | (paletteIndex << 1);
        }
    }
}
