using System.Buffers;
using System.Buffers.Binary;
using System.Numerics;
using Silk.NET.OpenGLES;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

#pragma warning disable CS0809 // 过时成员重写未过时成员
namespace Engine.Graphics;

public class CompressedTexture2D : Texture2D {
    const uint AstcMagic = 0x5CA1AB13;
    const int HeaderSize = 16;
    const int BlockBytes = 16;

    readonly InternalFormat m_internalFormat;
    readonly int m_blockWidth;
    readonly int m_blockHeight;

    public Point2 BlockSize => new(m_blockWidth, m_blockHeight);

    public CompressedTexture2D(int width, int height, int mipLevelsCount, ColorFormat colorFormat, int blockWidth, int blockHeight) {
        try {
            InitializeTexture2D(width, height, mipLevelsCount, colorFormat);
            int blockIndex = GetBlockIndex(blockWidth, blockHeight);
            if (blockIndex < 0) {
                throw new ArgumentException("Unsupported ASTC block footprint.", nameof(blockWidth));
            }
            m_blockWidth = blockWidth;
            m_blockHeight = blockHeight;
            // Khronos 按同一顺序为两组 ASTC 块尺寸分配连续枚举值。
            InternalFormat origin = colorFormat == ColorFormat.LinearLDR
                ? InternalFormat.CompressedRgbaAstc4x4
                : InternalFormat.CompressedSrgb8Alpha8Astc4x4;
            m_internalFormat = origin + blockIndex;
            VerifyDeviceLimits(width, height);
            AllocateTexture();
        }
        catch {
            base.Dispose();
            throw;
        }
    }

    public override void HandleDeviceReset() {
        if (!m_isDisposed) {
            AllocateTexture();
        }
    }

    public override void AllocateTexture() {
        VerifyNotDisposed();
        if (m_texture != 0) {
            return;
        }
        GLWrapper.GL.GenTextures(1, out uint texture);
        if (texture == 0) {
            throw new InvalidOperationException("OpenGL did not allocate an ASTC texture.");
        }
        m_texture = unchecked((int)texture);
        try {
            GLWrapper.BindTexture(TextureTarget.Texture2D, m_texture, false);
            GLWrapper.GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, MipLevelsCount - 1);
        }
        catch {
            DeleteTexture();
            throw;
        }
    }

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData<T>(int mipLevel, T[] source, int sourceStartIndex = 0) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData(int mipLevel, nint source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData<T>(int mipLevel, int x, int y, int width, int height, T[] source, int sourceStartIndex = 0) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData(int mipLevel, int x, int y, int width, int height, nint source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetDataInternal(int mipLevel, nint source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetDataInternal(int mipLevel, int x, int y, int width, int height, nint source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override unsafe void SetDataInternal(int mipLevel, void* source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override unsafe void SetDataInternal(int mipLevel, int x, int y, int width, int height, void* source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData(Image<Rgba32> source) => throw new InvalidOperationException();

    [Obsolete("Use the compressed upload overload.", true)]
    public override void SetData(int mipLevel, Image<Rgba32> source) => throw new InvalidOperationException();

    public unsafe void SetData(int mipLevel, int imageSize, nint source) => SetData(mipLevel, imageSize, source.ToPointer());

    public unsafe void SetData(int mipLevel, int imageSize, void* source) {
        if (source == null) {
            throw new ArgumentNullException(nameof(source));
        }
        (int width, int height) = VerifyUpload(mipLevel, imageSize);
        Upload(mipLevel, width, height, imageSize, source);
    }

    public unsafe void SetData(int mipLevel, ReadOnlySpan<byte> source) {
        (int width, int height) = VerifyUpload(mipLevel, source.Length);
        fixed (byte* data = source) {
            Upload(mipLevel, width, height, source.Length, data);
        }
    }

    (int Width, int Height) VerifyUpload(int mipLevel, int imageSize) {
        VerifyNotDisposed();
        ArgumentOutOfRangeException.ThrowIfNegative(mipLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(mipLevel, MipLevelsCount);
        int width = Math.Max(Width >> mipLevel, 1);
        int height = Math.Max(Height >> mipLevel, 1);
        if (imageSize != GetCompressedSize(width, height, m_blockWidth, m_blockHeight)) {
            throw new ArgumentException("Compressed data size must match the mip level's ASTC blocks.", nameof(imageSize));
        }
        if (m_texture == 0) {
            throw new InvalidOperationException("The ASTC texture is not allocated.");
        }
        return (width, height);
    }

    unsafe void Upload(int mipLevel, int width, int height, int imageSize, void* source) {
        GLWrapper.BindTexture(TextureTarget.Texture2D, m_texture, false);
        GLWrapper.GL.CompressedTexImage2D(
            TextureTarget.Texture2D, mipLevel, m_internalFormat, (uint)width, (uint)height, 0, (uint)imageSize, source);
    }

    public override int GetGpuMemoryUsage() {
        long bytes = 0;
        for (int mipLevel = 0; mipLevel < MipLevelsCount; mipLevel++) {
            int width = Math.Max(Width >> mipLevel, 1);
            int height = Math.Max(Height >> mipLevel, 1);
            bytes += GetCompressedSize(width, height, m_blockWidth, m_blockHeight);
        }
        return checked((int)bytes);
    }

    public new static CompressedTexture2D Load(Stream stream, bool linear = true, int mipLevelsCount = 1) {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfLessThan(mipLevelsCount, 1);
        if (!TryReadHeader(stream, out int width, out int height, out int blockWidth, out int blockHeight)) {
            throw new InvalidDataException("Invalid 2D ASTC header.");
        }
        long byteCount = GetCompressedSize(width, height, blockWidth, blockHeight);
        if (byteCount > Array.MaxLength) {
            throw new InvalidDataException("ASTC payload is too large for a managed buffer.");
        }
        if (stream.CanSeek && byteCount > stream.Length - stream.Position) {
            throw new EndOfStreamException("Truncated ASTC payload.");
        }
        VerifyDeviceLimits(width, height);

        byte[] buffer = ArrayPool<byte>.Shared.Rent((int)byteCount);
        try {
            Span<byte> payload = buffer.AsSpan(0, (int)byteCount);
            stream.ReadExactly(payload);
            CompressedTexture2D texture = new(
                width, height, mipLevelsCount, linear ? ColorFormat.LinearLDR : ColorFormat.SrgbLDR, blockWidth, blockHeight);
            try {
                texture.SetData(0, payload);
                return texture;
            }
            catch {
                texture.Dispose();
                throw;
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // 可定位流探测后恢复原位置，前向流消耗文件头。
    public static bool GetParameters(Stream stream, out int width, out int height, out int blockWidth, out int blockHeight) {
        ArgumentNullException.ThrowIfNull(stream);
        long position = stream.CanSeek ? stream.Position : -1;
        try {
            return TryReadHeader(stream, out width, out height, out blockWidth, out blockHeight);
        }
        finally {
            if (position >= 0) {
                stream.Position = position;
            }
        }
    }

    static bool TryReadHeader(Stream stream, out int width, out int height, out int blockWidth, out int blockHeight) {
        width = height = blockWidth = blockHeight = 0;
        Span<byte> header = stackalloc byte[HeaderSize];
        if (stream.ReadAtLeast(header, HeaderSize, throwOnEndOfStream: false) != HeaderSize
            || BinaryPrimitives.ReadUInt32LittleEndian(header) != AstcMagic
            || header[6] != 1
            || ReadDimension(header[13..]) != 1
            || GetBlockIndex(header[4], header[5]) < 0) {
            return false;
        }
        int imageWidth = ReadDimension(header[7..]);
        int imageHeight = ReadDimension(header[10..]);
        if (imageWidth == 0 || imageHeight == 0) {
            return false;
        }
        width = imageWidth;
        height = imageHeight;
        blockWidth = header[4];
        blockHeight = header[5];
        return true;
    }

    static int ReadDimension(ReadOnlySpan<byte> bytes) => bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);

    static long GetCompressedSize(int width, int height, int blockWidth, int blockHeight) =>
        (1L + (width - 1) / blockWidth) * (1L + (height - 1) / blockHeight) * BlockBytes;

    static int GetBlockIndex(int width, int height) => (width, height) switch {
        (4, 4) => 0,
        (5, 4) => 1,
        (5, 5) => 2,
        (6, 5) => 3,
        (6, 6) => 4,
        (8, 5) => 5,
        (8, 6) => 6,
        (8, 8) => 7,
        (10, 5) => 8,
        (10, 6) => 9,
        (10, 8) => 10,
        (10, 10) => 11,
        (12, 10) => 12,
        (12, 12) => 13,
        _ => -1
    };

    static void VerifyDeviceLimits(int width, int height) {
        if (!GLWrapper.GL_KHR_texture_compression_astc_ldr) {
            throw new NotSupportedException("ASTC textures are not supported on this device.");
        }
        int limit = GLWrapper.GL_MAX_TEXTURE_SIZE;
        if (limit > 0 && Math.Max(width, height) > limit) {
            throw new ArgumentOutOfRangeException(nameof(width), "ASTC texture dimensions exceed the device limit.");
        }
    }

    public override void InitializeTexture2D(int width, int height, int mipLevelsCount, ColorFormat colorFormat) {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(mipLevelsCount, 1);
        if (colorFormat is not (ColorFormat.LinearLDR or ColorFormat.SrgbLDR)) {
            throw new ArgumentException("Unsupported ASTC color format.", nameof(colorFormat));
        }
        Width = width;
        Height = height;
        ColorFormat = colorFormat;
        MipLevelsCount = Math.Min(mipLevelsCount, BitOperations.Log2((uint)Math.Max(width, height)) + 1);
    }
}

