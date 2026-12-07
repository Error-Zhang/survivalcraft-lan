using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Bmp;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Pbm;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Qoi;
using SixLabors.ImageSharp.Formats.Tga;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.PixelFormats;

namespace Game;

static class RemotePreviewImageDecoder {
    // 远程预览显式注册允许的解码器，TIFF 仅由本地图片入口处理。
    static readonly DecoderOptions s_options = new() {
        Configuration = new Configuration(
            new BmpConfigurationModule(),
            new GifConfigurationModule(),
            new JpegConfigurationModule(),
            new PbmConfigurationModule(),
            new PngConfigurationModule(),
            new QoiConfigurationModule(),
            new TgaConfigurationModule(),
            new WebpConfigurationModule()
        ) { PreferContiguousImageBuffers = true }
    };

    public static Image<Rgba32> Decode(ReadOnlySpan<byte> data, string declaredMediaType = null) {
        if (declaredMediaType != null) {
            IImageFormat format = Image.DetectFormat(s_options, data);
            if (!format.MimeTypes.Contains(declaredMediaType, StringComparer.OrdinalIgnoreCase)) {
                throw new FormatException($"The declared media type does not match the {format.Name} image.");
            }
        }

        return Image.Load<Rgba32>(s_options, data);
    }
}
