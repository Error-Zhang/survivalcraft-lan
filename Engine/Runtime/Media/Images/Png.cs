using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;

namespace Engine.Media {
    public static class Png {
        public enum Format {
            RGBA8 = 0,
            RGB8 = 1,
            L8 = 2,
            LA8 = 3,
            Indexed = 4
        }

        public struct PngInfo {
            public int Width;

            public int Height;

            public Format Format;
        }

        public static bool IsPngStream(Stream stream) => Image.IsStreamFormat(stream, ImageFileFormat.Png);

        public static PngInfo GetInfo(Stream stream) {
            ImageInfo info = Image.Identify(stream, ImageFileFormat.Png);
            PngInfo result = default;
            result.Width = info.Width;
            result.Height = info.Height;
            result.Format = info.Metadata.GetPngMetadata().ColorType switch {
                PngColorType.RgbWithAlpha => Format.RGBA8,
                PngColorType.Rgb => Format.RGB8,
                PngColorType.GrayscaleWithAlpha => Format.LA8,
                PngColorType.Grayscale => Format.L8,
                PngColorType.Palette => Format.Indexed,
                _ => throw new InvalidOperationException("Unsupported PNG pixel format.")
            };
            return result;
        }

        public static Image Load(Stream stream) => Image.Load(stream, ImageFileFormat.Png);

        public static void Save(Image image, Stream stream, Format format,
            PngCompressionLevel compressionLevel = PngCompressionLevel.DefaultCompression) =>
            Image.Save(image, stream, CreateEncoder(format, compressionLevel));

        internal static PngEncoder CreateEncoder(Format format, PngCompressionLevel compressionLevel) => new() {
            ColorType = format switch {
                Format.RGBA8 => PngColorType.RgbWithAlpha,
                Format.RGB8 => PngColorType.Rgb,
                Format.LA8 => PngColorType.GrayscaleWithAlpha,
                Format.L8 => PngColorType.Grayscale,
                Format.Indexed => PngColorType.Palette,
                _ => throw new InvalidOperationException("Unsupported PNG pixel format.")
            },
            CompressionLevel = compressionLevel,
            TransparentColorMode = PngTransparentColorMode.Clear
        };
    }
}
