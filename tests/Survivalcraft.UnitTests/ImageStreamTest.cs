using Engine;
using Engine.Media;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class ImageStreamTest {
    [Theory]
    [InlineData(3, 7)]
    [InlineData(7, 3)]
    public void RectangularLegacyConversionsKeepAllRowsAndOwnIndependentPixelData(int width, int height) {
        LegacyImage legacy = new(width, height);
        for (int index = 0; index < legacy.Pixels.Length; index++) {
            legacy.Pixels[index] = new Color(index, index + 20, 80, 255);
        }

        using Image image = new(legacy);
        LegacyImage converted = new(image);
        Assert.Equal(legacy.Pixels, converted.Pixels);

        image.SetPixel(0, 0, new Color(99, 50, 70));
        Assert.NotEqual(image.GetPixel(0, 0), converted.Pixels[0]);
        Assert.Equal(legacy.Pixels[0], converted.Pixels[0]);
    }

    [Theory]
    [InlineData(ImageFileFormat.Bmp)]
    [InlineData(ImageFileFormat.Png)]
    [InlineData(ImageFileFormat.Jpg)]
    [InlineData(ImageFileFormat.Gif)]
    [InlineData(ImageFileFormat.Pbm)]
    [InlineData(ImageFileFormat.Qoi)]
    [InlineData(ImageFileFormat.Tiff)]
    [InlineData(ImageFileFormat.Tga)]
    [InlineData(ImageFileFormat.WebP)]
    public void SaveCompletesOnTheProvidedStreamAndTypedLoadHandlesNonSeekableInputs(ImageFileFormat format) {
        using Image image = new(3, 5);
        image.SetPixel(1, 2, new Color(255, 100, 20));

        using SynchronousStream encoded = new();
        Image.Save(image, encoded, format, saveAlpha: false);
        using FragmentedInput input = new(encoded.ToArray(), seekable: false);
        using Image decoded = format switch {
            ImageFileFormat.Bmp => Bmp.Load(input),
            ImageFileFormat.Png => Png.Load(input),
            ImageFileFormat.Jpg => Jpg.Load(input),
            _ => Image.Load(input, format)
        };

        Assert.Equal(3, decoded.Width);
        Assert.Equal(5, decoded.Height);
        Assert.True(input.CanRead);
        Assert.True(encoded.CanWrite);
    }

    [Fact]
    public void SeekableProbeAndIdentificationPreserveOffset() {
        using Image image = new(3, 5);
        using MemoryStream stream = new();
        stream.Write(new byte[13]);
        Png.Save(image, stream, Png.Format.RGB8);
        stream.Position = 13;

        Assert.True(Png.IsPngStream(stream));
        Assert.False(Bmp.IsBmpStream(stream));
        Assert.Equal(ImageFileFormat.Png, Image.DetermineFileFormat(stream));
        Assert.Equal(ImageFileFormat.Png, Image.DetermineFileFormat(".PNG"));
        Assert.Equal(5, Png.GetInfo(stream).Height);
        Assert.Equal(13, stream.Position);
        Assert.Throws<FormatException>(() => Bmp.Load(stream));
        Assert.Equal(13, stream.Position);

        using Image decoded = Png.Load(stream);
        Assert.Equal(3, decoded.Width);
    }

    [Fact]
    public void BitmapHeaderAcceptsShortReadsAndRejectsIncompleteInput() {
        using Image image = new(2, 6);
        using MemoryStream encoded = new();
        Bmp.Save(image, encoded, Bmp.Format.RGB8);
        byte[] data = encoded.ToArray();

        using FragmentedInput complete = new(data, seekable: false);
        Bmp.BitmapHeader header = Bmp.ReadHeader(complete);
        Assert.Equal(2, header.Width);
        Assert.Equal(6, Math.Abs(header.Height));

        using FragmentedInput incomplete = new(data[..30], seekable: false);
        Assert.Throws<InvalidOperationException>(() => Bmp.ReadHeader(incomplete));
    }

    [Fact]
    public void PixelSnapshotsReflectFastWritesAndPartiallyCompletedEdits() {
        using Image image = new(2, 1);
        Color[] before = image.Pixels;
        Rgba32 red = new(255, 0, 0);
        image.SetPixelFast(0, 0, red);
        Assert.Equal(new Color(red.PackedValue), image.Pixels[0]);
        Assert.NotEqual(image.Pixels[0], before[0]);

        Rgba32 green = new(0, 255, 0);
        Assert.Throws<InvalidOperationException>(() => image.ProcessPixelRows(accessor => {
            accessor.GetRowSpan(0)[0] = green;
            throw new InvalidOperationException();
        }));
        Assert.Equal(new Color(green.PackedValue), image.Pixels[0]);
        Assert.True(new Rgba32(255, 12, 34, 0).IsCompletelyTransparent());
    }

    sealed class SynchronousStream : MemoryStream {
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Unexpected asynchronous write");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Unexpected asynchronous write");
    }

    sealed class FragmentedInput(byte[] source, bool seekable) : Stream {
        readonly MemoryStream m_buffer = new(source);

        public override bool CanRead => m_buffer.CanRead;
        public override bool CanSeek => seekable;
        public override bool CanWrite => false;
        public override long Length => seekable ? m_buffer.Length : throw new NotSupportedException();
        public override long Position {
            get => seekable ? m_buffer.Position : throw new NotSupportedException();
            set {
                if (!seekable) {
                    throw new NotSupportedException();
                }
                m_buffer.Position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => m_buffer.Read(buffer, offset, Math.Min(7, count));
        public override int Read(Span<byte> buffer) => m_buffer.Read(buffer[..Math.Min(7, buffer.Length)]);
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => seekable ? m_buffer.Seek(offset, origin) : throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) {
            if (disposing) {
                m_buffer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
