using System.IO.Compression;

namespace Survivalcraft.Transport;

public static class PacketPayloadCompression {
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

    public static void Decompress(byte[] input, Stream output) {
        using MemoryStream source = new(input, writable: false);
        using DeflateStream decompressor = new(source, CompressionMode.Decompress);
        decompressor.CopyTo(output);
    }
}
