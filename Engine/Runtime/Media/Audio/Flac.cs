using System.Buffers;
using NAudio.Flac;

namespace Engine.Media;

public static class Flac {
    static volatile Func<Stream, StreamingSource> s_openDecoder = static stream => new FlacStreamingSource(stream);

    // 宿主在打开期间借用输入流，返回的解码源必须独立于输入流。
    public static void SetDecoder(Func<Stream, StreamingSource> openDecoder) {
        ArgumentNullException.ThrowIfNull(openDecoder);
        s_openDecoder = openDecoder;
    }

    public static bool IsFlacStream(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        long position = stream.Position;
        try {
            stream.Position = 0;
            ID3v2.SkipTag(stream);
            Span<byte> signature = stackalloc byte[4];
            stream.ReadExactly(signature);
            return signature.SequenceEqual("fLaC"u8);
        }
        finally {
            stream.Position = position;
        }
    }

    public static StreamingSource Stream(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        stream.Position = 0;
        return s_openDecoder(stream);
    }

    public static SoundData Load(Stream stream) {
        using StreamingSource source = Stream(stream);
        return SoundData.DecodePcm(source);
    }

    public class FlacStreamingSource : StreamingSource {
        const int MaximumBlockFrames = ushort.MaxValue;

        readonly MemoryStream m_encoded;
        readonly FlacReader m_reader;
        long m_bytePosition;

        public override int ChannelsCount => m_reader.WaveFormat.Channels;
        public override int SamplingFrequency => m_reader.WaveFormat.SampleRate;
        public override long BytesCount => m_reader.Length;
        int FrameSize => ChannelsCount * sizeof(short);

        public override long Position {
            get => m_bytePosition / FrameSize;
            set {
                if (!m_reader.CanSeek) {
                    throw new NotSupportedException("Underlying stream cannot be seeked.");
                }
                if (value < 0 || value > BytesCount / FrameSize) {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }
                long target = value * FrameSize;
                // 托管解码器向上取块边界，先选一个 FLAC 块以内一定可达的位置。
                m_reader.Position = Math.Max(0, value - MaximumBlockFrames) * FrameSize;
                m_bytePosition = m_reader.Position;
                if (m_bytePosition > target) {
                    throw new InvalidDataException("FLAC block offset exceeds the requested sample.");
                }
                if (m_bytePosition < target) {
                    // 托管解码器先定位到 FLAC 块，再跳过块内的 PCM 字节。
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
                    try {
                        while (m_bytePosition < target) {
                            int read = Read(buffer, 0, (int)Math.Min(buffer.Length, target - m_bytePosition));
                            if (read == 0) {
                                throw new EndOfStreamException("FLAC seek reached the end before the requested sample.");
                            }
                        }
                    }
                    finally {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }
                }
            }
        }

        public FlacStreamingSource(Stream stream) : this(CopyEncodedStream(stream)) { }

        FlacStreamingSource(MemoryStream encoded) {
            m_encoded = encoded;
            try {
                m_reader = new FlacReader(encoded);
            }
            catch {
                encoded.Dispose();
                throw;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) {
            ArgumentNullException.ThrowIfNull(buffer);
            if (offset < 0 || count < 0 || offset > buffer.Length - count) {
                throw new InvalidOperationException("Invalid range.");
            }

            int bytesRead = m_reader.Read(buffer, offset, (int)Math.Min(count, BytesCount - m_bytePosition));
            m_bytePosition += bytesRead;
            return bytesRead;
        }

        public override StreamingSource Duplicate() {
            m_encoded.TryGetBuffer(out ArraySegment<byte> encoded);
            return new FlacStreamingSource(new MemoryStream(encoded.Array, encoded.Offset, encoded.Count, writable: false, publiclyVisible: true));
        }

        public override void Dispose() {
            try {
                m_reader.Dispose();
            }
            finally {
                m_encoded.Dispose();
            }
        }

        static MemoryStream CopyEncodedStream(Stream stream) {
            ArgumentNullException.ThrowIfNull(stream);
            MemoryStream encoded = new();
            try {
                stream.Position = 0;
                stream.CopyTo(encoded);
                encoded.Position = 0;
                return encoded;
            }
            catch {
                encoded.Dispose();
                throw;
            }
        }
    }
}
