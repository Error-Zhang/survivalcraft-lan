using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Bmp;

namespace Engine.Media {
    public static class Bmp {
        public enum Format {
            RGBA8 = 0,
            RGB8 = 1,
            Pixel1 = 2,
            Pixel16 = 3,
            Pixel2 = 4,
            Pixel4 = 5,
            Pixel8 = 6
        }

        public struct BmpInfo {
            public int Width;

            public int Height;

            public Format Format;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BitmapHeader {
            public byte Type1;

            public byte Type2;

            public int Size;

            public short Reserved1;

            public short Reserved2;

            public int OffBits;

            public int Size2;

            public int Width;

            public int Height;

            public short Planes;

            public short BitCount;

            public int Compression;

            public int SizeImage;

            public int XPelsPerMeter;

            public int YPelsPerMeter;

            public int ClrUsed;

            public int ClrImportant;
        }

        public static bool IsBmpStream(Stream stream) => Image.IsStreamFormat(stream, ImageFileFormat.Bmp);

        public static BmpInfo GetInfo(Stream stream) {
            ImageInfo info = Image.Identify(stream, ImageFileFormat.Bmp);
            BmpInfo result = default;
            result.Width = info.Width;
            result.Height = info.Height;
            return !ImageSharpBitsPerPixel2EngineBmpFormat.TryGetValue(info.Metadata.GetBmpMetadata().BitsPerPixel, out result.Format)
                ? throw new InvalidOperationException("Unsupported BMP pixel format.")
                : result;
        }

        public static Image Load(Stream stream) => Image.Load(stream, ImageFileFormat.Bmp);

        public static void Save(Image image, Stream stream, Format format) => Image.Save(image, stream, CreateEncoder(format));

        internal static BmpEncoder CreateEncoder(Format format) {
            if (!EngineBmpFormat2ImageSharpBitsPerPixel.TryGetValue(format, out BmpBitsPerPixel bitsPerPixel)) {
                throw new InvalidOperationException("Unsupported BMP pixel format.");
            }
            return new BmpEncoder { BitsPerPixel = bitsPerPixel };
        }

        public static BitmapHeader ReadHeader(Stream stream) {
            ArgumentNullException.ThrowIfNull(stream);
            if (!BitConverter.IsLittleEndian) {
                throw new InvalidOperationException("Unsupported system endianness.");
            }
            Span<byte> bytes = stackalloc byte[Utilities.SizeOf<BitmapHeader>()];
            try {
                stream.ReadExactly(bytes);
            }
            catch (EndOfStreamException exception) {
                throw new InvalidOperationException("Invalid BMP header.", exception);
            }
            BitmapHeader header = Utilities.ArrayToStructure<BitmapHeader>(bytes);
            if (header.Type1 != 'B' || header.Type2 != 'M' || header.Size2 < 40 || header.Planes != 1
                || header.Width <= 0 || header.Height is 0 or int.MinValue) {
                throw new InvalidOperationException("Invalid BMP header.");
            }
            if (header.Compression != 0) {
                throw new InvalidOperationException("Unsupported BMP compression.");
            }
            return header;
        }

        public static readonly Dictionary<Format, BmpBitsPerPixel> EngineBmpFormat2ImageSharpBitsPerPixel = new() {
            { Format.RGBA8, BmpBitsPerPixel.Pixel32 },
            { Format.RGB8, BmpBitsPerPixel.Pixel24 },
            { Format.Pixel1, BmpBitsPerPixel.Pixel1 },
            { Format.Pixel16, BmpBitsPerPixel.Pixel16 },
            { Format.Pixel2, BmpBitsPerPixel.Pixel2 },
            { Format.Pixel4, BmpBitsPerPixel.Pixel4 },
            { Format.Pixel8, BmpBitsPerPixel.Pixel8 }
        };

        public static readonly Dictionary<BmpBitsPerPixel, Format> ImageSharpBitsPerPixel2EngineBmpFormat = new() {
            { BmpBitsPerPixel.Pixel32, Format.RGBA8 },
            { BmpBitsPerPixel.Pixel24, Format.RGB8 },
            { BmpBitsPerPixel.Pixel1, Format.Pixel1 },
            { BmpBitsPerPixel.Pixel16, Format.Pixel16 },
            { BmpBitsPerPixel.Pixel2, Format.Pixel2 },
            { BmpBitsPerPixel.Pixel4, Format.Pixel4 },
            { BmpBitsPerPixel.Pixel8, Format.Pixel8 }
        };
    }
}
