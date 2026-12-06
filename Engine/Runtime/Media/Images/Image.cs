using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Pbm;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Qoi;
using SixLabors.ImageSharp.Formats.Tga;
using SixLabors.ImageSharp.Formats.Tiff;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;
using ImageSharpImage = SixLabors.ImageSharp.Image;

namespace Engine.Media;

public class Image : IDisposable {
    public static IImageFormatConfigurationModule[] ImageSharpModules = [
        new BmpConfigurationModule(),
        new GifConfigurationModule(),
        new JpegConfigurationModule(),
        new PbmConfigurationModule(),
        new PngConfigurationModule(),
        new QoiConfigurationModule(),
        new TgaConfigurationModule(),
        new TiffConfigurationModule(),
        new WebpConfigurationModule()
    ];

    public static Configuration DefaultImageSharpConfiguration = new(ImageSharpModules) {
        PreferContiguousImageBuffers = true,
        ReadOrigin = ReadOrigin.Current
    };

    public static DecoderOptions DefaultImageSharpDecoderOptions = new() { Configuration = DefaultImageSharpConfiguration };
    public static readonly JpegEncoder DefaultJpegEncoder = Jpg.CreateEncoder(95);
    public static readonly GifEncoder DefaultGifEncoder = new() { ColorTableMode = GifColorTableMode.Local };

    public static readonly Dictionary<string, ImageFileFormat> Name2EngineImageFormat = new(StringComparer.OrdinalIgnoreCase) {
        { "bmp", ImageFileFormat.Bmp },
        { "png", ImageFileFormat.Png },
        { "jpg", ImageFileFormat.Jpg },
        { "jpeg", ImageFileFormat.Jpg },
        { "gif", ImageFileFormat.Gif },
        { "pbm", ImageFileFormat.Pbm },
        { "qoi", ImageFileFormat.Qoi },
        { "tiff", ImageFileFormat.Tiff },
        { "tga", ImageFileFormat.Tga },
        { "webp", ImageFileFormat.WebP }
    };

    public readonly Image<Rgba32> m_trueImage;
    Color[] m_pixels;
    bool m_isDisposed;

    public int Width => m_trueImage.Width;

    public int Height => m_trueImage.Height;

    // 返回像素副本，更新图像时重新生成。
    public Color[] Pixels {
        get {
            if (m_pixels == null) {
                Color[] pixels = new Color[checked(Width * Height)];
                CopyPixelsTo(pixels);
                m_pixels = pixels;
            }
            return m_pixels;
        }
    }

    public Image(Image image) {
        ArgumentNullException.ThrowIfNull(image);
        m_trueImage = image.m_trueImage.Clone();
    }

    // 接管 ImageSharp 图像，随包装器一同释放。
    public Image(Image<Rgba32> image) {
        ArgumentNullException.ThrowIfNull(image);
        m_trueImage = image;
    }

    public Image(LegacyImage image) {
        ArgumentNullException.ThrowIfNull(image);
        m_trueImage = ImageSharpImage.LoadPixelData(
            DefaultImageSharpConfiguration,
            (ReadOnlySpan<Rgba32>)MemoryMarshal.Cast<Color, Rgba32>(image.Pixels.AsSpan()),
            image.Width,
            image.Height
        );
    }

    public Image(int width, int height) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        m_trueImage = new Image<Rgba32>(DefaultImageSharpConfiguration, width, height);
    }

    public void CopyPixelsTo(Span<Color> destination) =>
        m_trueImage.CopyPixelDataTo(MemoryMarshal.Cast<Color, Rgba32>(destination));

    public Rgba32 GetPixelFast(int x, int y) => m_trueImage[x, y];

    public Color GetPixel(int x, int y) => x < 0 || x >= Width ? throw new ArgumentOutOfRangeException(nameof(x)) :
        y < 0 || y >= Height ? throw new ArgumentOutOfRangeException(nameof(y)) : new Color(m_trueImage[x, y].PackedValue);

    public Rgba32 SetPixelFast(int x, int y, Rgba32 color) {
        m_trueImage[x, y] = color;
        m_pixels = null;
        return color;
    }

    public void SetPixel(int x, int y, Color color) {
        if (x < 0 || x >= Width) {
            throw new ArgumentOutOfRangeException(nameof(x));
        }
        if (y < 0 || y >= Height) {
            throw new ArgumentOutOfRangeException(nameof(y));
        }
        SetPixelFast(x, y, new Rgba32(color.PackedValue));
    }

    public static void PremultiplyAlpha(Image image) => image.ProcessPixels(static pixel => pixel.PremultiplyAlpha());

    public static ImageFileFormat DetermineFileFormat(string extension) {
        ArgumentException.ThrowIfNullOrEmpty(extension);
        string name = extension[0] == '.' ? extension[1..] : extension;
        return Name2EngineImageFormat.TryGetValue(name, out ImageFileFormat format)
            ? format
            : throw new InvalidOperationException("Unsupported image file format.");
    }

    public static ImageFileFormat DetermineFileFormat(Stream stream) => DetermineFileFormat(DetectFormat(stream).Name);

    internal static bool IsStreamFormat(Stream stream, ImageFileFormat expectedFormat) {
        try {
            return Name2EngineImageFormat.TryGetValue(DetectFormat(stream).Name, out ImageFileFormat format) && format == expectedFormat;
        }
        catch (UnknownImageFormatException) {
            return false;
        }
    }

    static IImageFormat DetectFormat(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek) {
            return ImageSharpImage.DetectFormat(DefaultImageSharpDecoderOptions, stream);
        }
        long position = stream.Position;
        try {
            return ImageSharpImage.DetectFormat(DefaultImageSharpDecoderOptions, stream);
        }
        finally {
            stream.Position = position;
        }
    }

    internal static ImageInfo Identify(Stream stream, ImageFileFormat expectedFormat) {
        ArgumentNullException.ThrowIfNull(stream);
        long? position = stream.CanSeek ? stream.Position : null;
        try {
            ImageInfo info = ImageSharpImage.Identify(DefaultImageSharpDecoderOptions, stream);
            VerifyFormat(info.Metadata.DecodedImageFormat, expectedFormat);
            return info;
        }
        finally {
            if (position.HasValue) {
                stream.Position = position.Value;
            }
        }
    }

    static void VerifyFormat(IImageFormat format, ImageFileFormat expectedFormat) {
        if (format == null || !Name2EngineImageFormat.TryGetValue(format.Name, out ImageFileFormat identified) || identified != expectedFormat) {
            throw new FormatException($"Image format ({format?.Name ?? "unknown"}) is not {expectedFormat}.");
        }
    }

    public static Image Load(Stream stream, ImageFileFormat format) {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream.CanSeek) {
            IImageFormat identified = DetectFormat(stream);
            VerifyFormat(identified, format);
            IImageDecoder decoder = DefaultImageSharpDecoderOptions.Configuration.ImageFormatsManager.GetDecoder(identified);
            return new Image(decoder.Decode<Rgba32>(DefaultImageSharpDecoderOptions, stream));
        }

        // 不可定位的流只由 ImageSharp 一次读取，同时从解码元数据验证格式。
        Image<Rgba32> decoded = ImageSharpImage.Load<Rgba32>(DefaultImageSharpDecoderOptions, stream);
        try {
            VerifyFormat(decoded.Metadata.DecodedImageFormat, format);
            return new Image(decoded);
        }
        catch {
            decoded.Dispose();
            throw;
        }
    }

    public static Image Load(string fileName, ImageFileFormat format) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Load(stream, format);
    }

    public static Image Load(Stream stream) => new(ImageSharpImage.Load<Rgba32>(DefaultImageSharpDecoderOptions, stream));

    public static Image Load(string fileName) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Load(stream);
    }

    public static void Save(Image image, Stream stream, ImageFileFormat format, bool saveAlpha) {
        IImageEncoder encoder = format switch {
            ImageFileFormat.Bmp => Bmp.CreateEncoder(saveAlpha ? Bmp.Format.RGBA8 : Bmp.Format.RGB8),
            ImageFileFormat.Png => Png.CreateEncoder(saveAlpha ? Png.Format.RGBA8 : Png.Format.RGB8, PngCompressionLevel.DefaultCompression),
            ImageFileFormat.Jpg => DefaultJpegEncoder,
            ImageFileFormat.Gif => DefaultGifEncoder,
            ImageFileFormat.Pbm => new PbmEncoder(),
            ImageFileFormat.Qoi => new QoiEncoder {
                ColorSpace = QoiColorSpace.SrgbWithLinearAlpha,
                Channels = saveAlpha ? QoiChannels.Rgba : QoiChannels.Rgb
            },
            ImageFileFormat.Tiff => new TiffEncoder { BitsPerPixel = saveAlpha ? TiffBitsPerPixel.Bit32 : TiffBitsPerPixel.Bit24 },
            ImageFileFormat.Tga => new TgaEncoder {
                BitsPerPixel = saveAlpha ? TgaBitsPerPixel.Pixel32 : TgaBitsPerPixel.Pixel24,
                Compression = TgaCompression.RunLength
            },
            ImageFileFormat.WebP => new WebpEncoder {
                TransparentColorMode = saveAlpha ? WebpTransparentColorMode.Preserve : WebpTransparentColorMode.Clear,
                FileFormat = WebpFileFormatType.Lossless
            },
            _ => throw new InvalidOperationException("Unsupported image file format.")
        };
        Save(image, stream, encoder);
    }

    internal static void Save(Image image, Stream stream, IImageEncoder encoder) {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(stream);
        image.m_trueImage.Save(stream, encoder);
    }

    public static void Save(Image image, string fileName, ImageFileFormat format, bool saveAlpha) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Create);
        Save(image, stream, format, saveAlpha);
    }

    public void ProcessPixelRows(PixelAccessorAction<Rgba32> accessorAction, bool shouldUpdatePixelsCache = true) {
        try {
            m_trueImage.ProcessPixelRows(accessorAction);
        }
        finally {
            if (shouldUpdatePixelsCache) {
                m_pixels = null;
            }
        }
    }

    public void ProcessPixels(Func<Rgba32, Rgba32> pixelFunc, bool shouldUpdatePixelsCache = true) {
        ArgumentNullException.ThrowIfNull(pixelFunc);
        ProcessPixelRows(
            accessor => {
                for (int y = 0; y < accessor.Height; y++) {
                    foreach (ref Rgba32 pixel in accessor.GetRowSpan(y)) {
                        pixel = pixelFunc(pixel);
                    }
                }
            },
            shouldUpdatePixelsCache
        );
    }

    public void Dispose() {
        if (!m_isDisposed) {
            m_isDisposed = true;
            m_pixels = null;
            m_trueImage.Dispose();
        }
    }

    public static implicit operator Image(Image<Rgba32> image) => new(image);

    // 借用底层图像，生命周期由包装器负责。
    public static implicit operator Image<Rgba32>(Image image) => image.m_trueImage;
}
