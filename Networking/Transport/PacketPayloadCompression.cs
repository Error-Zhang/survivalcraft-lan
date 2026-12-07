using System.IO.Compression;
using System.Buffers;

namespace Survivalcraft.Transport;

public static class PacketPayloadCompression {
    public const int MaximumDecompressedBytes = PacketFragmenter.MaximumMessageLength;

    public static byte[] Compress(Stream input) {
        using MemoryStream output = new();
        using (DeflateStream compressor = new(output, CompressionLevel.Fastest, leaveOpen: true)) {
            input.CopyTo(compressor);
        }
        return output.ToArray();
    }

    public static byte[] Decompress(byte[] input) {
        using MemoryStream output = DecompressToStream(input);
        return output.ToArray();
    }

    public static MemoryStream DecompressToStream(byte[] input) {
        MemoryStream output = new();
        try {
            Decompress(input, output);
            output.Position = 0;
            return output;
        }
        catch {
            output.Dispose();
            throw;
        }
    }

    public static void Decompress(byte[] input, Stream output, int maximumOutputBytes = MaximumDecompressedBytes) {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumOutputBytes);
        using MemoryStream source = new(input, writable: false);
        using DeflateStream decompressor = new(source, CompressionMode.Decompress);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);
        int totalBytes = 0;
        try {
            int read;
            while ((read = decompressor.Read(buffer, 0, buffer.Length)) > 0) {
                if (read > maximumOutputBytes - totalBytes) {
                    throw new InvalidDataException($"解压后的联机数据超过 {maximumOutputBytes} 字节。");
                }
                output.Write(buffer, 0, read);
                totalBytes += read;
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
