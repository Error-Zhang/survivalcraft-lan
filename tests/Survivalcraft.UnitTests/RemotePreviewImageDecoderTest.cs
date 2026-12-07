using Engine;
using Engine.Media;
using Game;
using Xunit;
using Image = Engine.Media.Image;
using UnknownImageFormatException = SixLabors.ImageSharp.UnknownImageFormatException;

namespace Survivalcraft.UnitTests;

public sealed class RemotePreviewImageDecoderTest {
    [Theory]
    [InlineData(ImageFileFormat.Bmp)]
    [InlineData(ImageFileFormat.Gif)]
    [InlineData(ImageFileFormat.Jpg)]
    [InlineData(ImageFileFormat.Pbm)]
    [InlineData(ImageFileFormat.Png)]
    [InlineData(ImageFileFormat.Qoi)]
    [InlineData(ImageFileFormat.Tga)]
    [InlineData(ImageFileFormat.WebP)]
    public void RemotePreviewKeepsOtherSupportedFormats(ImageFileFormat format) {
        using var decoded = RemotePreviewImageDecoder.Decode(EncodeImage(format));

        Assert.Equal(3, decoded.Width);
        Assert.Equal(5, decoded.Height);
    }

    [Theory]
    [InlineData(ImageFileFormat.Png, "IMAGE/PNG")]
    [InlineData(ImageFileFormat.Jpg, "image/jpeg")]
    public void RemotePreviewAcceptsMatchingDeclaredMediaType(ImageFileFormat format, string mediaType) {
        using var decoded = RemotePreviewImageDecoder.Decode(EncodeImage(format), mediaType);

        Assert.Equal(3, decoded.Width);
        Assert.Equal(5, decoded.Height);
    }

    [Fact]
    public void RemotePreviewRejectsMismatchedDeclaredMediaType() {
        byte[] png = EncodeImage(ImageFileFormat.Png);

        Assert.Throws<FormatException>(() => RemotePreviewImageDecoder.Decode(png, "image/jpeg"));
    }

    [Fact]
    public void RemotePreviewRejectsTiffAndLocalReadersKeepTiff() {
        byte[] tiff = EncodeImage(ImageFileFormat.Tiff);

        Assert.Throws<UnknownImageFormatException>(() => RemotePreviewImageDecoder.Decode(tiff));
        Assert.Throws<UnknownImageFormatException>(() => RemotePreviewImageDecoder.Decode(tiff, "image/tiff"));
        Assert.Throws<UnknownImageFormatException>(() => PostIconDecoder.Decode(tiff, isRemote: true));

        using var embedded = PostIconDecoder.Decode(tiff, isRemote: false);
        using MemoryStream stream = new(tiff);
        using Image local = Image.Load(stream);
        Assert.Equal(3, embedded.Width);
        Assert.Equal(5, embedded.Height);
        Assert.Equal(new Color(255, 100, 20), local.GetPixel(1, 2));
    }

    static byte[] EncodeImage(ImageFileFormat format) {
        using Image image = new(3, 5);
        image.SetPixel(1, 2, new Color(255, 100, 20));
        using MemoryStream stream = new();
        Image.Save(image, stream, format, saveAlpha: false);
        return stream.ToArray();
    }
}
