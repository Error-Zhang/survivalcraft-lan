using SixLabors.ImageSharp.Formats.Jpeg;

namespace Engine.Media {
    public static class Jpg {
        public static bool IsJpgStream(Stream stream) => Image.IsStreamFormat(stream, ImageFileFormat.Jpg);

        public static Image Load(Stream stream) => Image.Load(stream, ImageFileFormat.Jpg);

        public static void Save(Image image, Stream stream, int quality) => Image.Save(image, stream, CreateEncoder(quality));

        internal static JpegEncoder CreateEncoder(int quality) {
            ArgumentOutOfRangeException.ThrowIfLessThan(quality, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(quality, 100);
            return new JpegEncoder { Quality = quality, ColorType = JpegEncodingColor.YCbCrRatio420 };
        }
    }
}
