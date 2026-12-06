using System.Buffers;
using System.Runtime.CompilerServices;
using Silk.NET.OpenGLES;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Image = Engine.Media.Image;
using Rectangle = Engine.Rectangle;

namespace Engine.Graphics;

static class ColorReadback {
    public static Span<T> GetDestination<T>(T[] target, int startIndex, Rectangle rectangle, PixelType pixelType) where T : unmanaged {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(startIndex, target.Length);
        int elementSize = Unsafe.SizeOf<T>();
        int pixelSize = pixelType == PixelType.Float ? 4 * sizeof(float) : Unsafe.SizeOf<Rgba32>();
        if (pixelSize % elementSize != 0) {
            throw new ArgumentException("The target array element size must divide the RGBA pixel size.", nameof(target));
        }
        int elementsPerPixel = pixelSize / elementSize;
        if ((target.Length - startIndex) / elementsPerPixel < (long)rectangle.Width * rectangle.Height) {
            throw new ArgumentException("The target array does not have enough space for the RGBA pixels.", nameof(target));
        }
        return target.AsSpan(startIndex);
    }

    public static unsafe void Read<T>(Span<T> destination, Rectangle rectangle, PixelType pixelType) where T : unmanaged {
        fixed (T* pixels = destination) {
            Read((nint)pixels, rectangle, pixelType);
        }
    }

    public static unsafe void Read(nint destination, Rectangle rectangle, PixelType pixelType) =>
        GLWrapper.GL.ReadPixels(
            rectangle.Left,
            rectangle.Top,
            (uint)rectangle.Width,
            (uint)rectangle.Height,
            PixelFormat.Rgba,
            pixelType,
            destination.ToPointer()
        );

    public static unsafe Image ReadImage(Rectangle rectangle) {
        Image<Rgba32> image = new(Image.DefaultImageSharpConfiguration, rectangle.Width, rectangle.Height);
        try {
            if (image.DangerousTryGetSinglePixelMemory(out Memory<Rgba32> memory)) {
                using MemoryHandle pixels = memory.Pin();
                Read((nint)pixels.Pointer, rectangle, PixelType.UnsignedByte);
            }
            else {
                CopyRows(image, rectangle);
            }
            return new Image(image);
        }
        catch {
            image.Dispose();
            throw;
        }
    }

    static void CopyRows(Image<Rgba32> image, Rectangle rectangle) {
        int width = rectangle.Width;
        Rgba32[] pixels = ArrayPool<Rgba32>.Shared.Rent(checked(width * rectangle.Height));
        try {
            Read(pixels.AsSpan(), rectangle, PixelType.UnsignedByte);
            image.ProcessPixelRows(rows => {
                for (int y = 0; y < rows.Height; y++) {
                    pixels.AsSpan(y * width, width).CopyTo(rows.GetRowSpan(y));
                }
            });
        }
        finally {
            ArrayPool<Rgba32>.Shared.Return(pixels);
        }
    }
}
