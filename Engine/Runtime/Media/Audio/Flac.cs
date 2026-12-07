using System.Runtime.InteropServices;
using SimpleFlac;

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
            SkipTag(stream);
            Span<byte> signature = stackalloc byte[4];
            return stream.ReadAtLeast(signature, signature.Length, false) == signature.Length
                && signature.SequenceEqual("fLaC"u8);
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

    static void SkipTag(Stream stream) {
        Span<byte> prefix = stackalloc byte[10];
        if (stream.ReadAtLeast(prefix, prefix.Length, false) == prefix.Length
            && SoundData.TryGetTagLength(prefix, out int length)
            && length <= stream.Length) {
            stream.Position = length;
        }
        else {
            stream.Position = 0;
        }
    }

    public class FlacStreamingSource : StreamingSource {
        readonly MemoryStream m_encoded;
        readonly FlacDecoder m_decoder;
        readonly List<FrameOffset> m_frameOffsets;
        readonly int m_sampleShift;
        int m_readOffset;
        long m_samplePosition;

        readonly record struct FrameOffset(long SamplePosition, long BytePosition) : IComparable<FrameOffset> {
            public int CompareTo(FrameOffset other) => SamplePosition.CompareTo(other.SamplePosition);
        }

        public override int ChannelsCount => m_decoder.ChannelCount;
        public override int SamplingFrequency => m_decoder.SampleRate;
        public override long BytesCount { get; }
        int FrameSize => ChannelsCount * sizeof(short);

        public override long Position {
            get => m_samplePosition;
            set {
                if (value < 0 || value > BytesCount / FrameSize) {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }
                if (value == m_samplePosition) {
                    return;
                }
                SeekToSample(value);
            }
        }

        public FlacStreamingSource(Stream stream) : this(CopyEncodedStream(stream)) { }

        FlacStreamingSource(MemoryStream encoded) {
            m_encoded = encoded;
            FlacDecoder decoder = null;
            try {
                SkipTag(encoded);
                decoder = new FlacDecoder(encoded);
                m_decoder = decoder;
                if (ChannelsCount is < 1 or > 2 || SamplingFrequency is < 8000 or > 192000) {
                    throw new InvalidDataException("Unsupported FLAC playback format.");
                }
                m_sampleShift = 16 - decoder.BitsPerSample;
                m_frameOffsets = [new FrameOffset(0, decoder.NextFrameBytePosition)];

                if (decoder.StreamSampleCount is long totalSamples) {
                    BytesCount = totalSamples * FrameSize;
                }
                else {
                    // 只有文件省略样本总数时，打开时才需要扫描所有帧。
                    while (DecodeFrame()) { }
                    BytesCount = decoder.RunningSampleCount * FrameSize;
                    Rewind(m_frameOffsets[0]);
                }
            }
            catch {
                if (decoder != null) {
                    decoder.Dispose();
                }
                else {
                    encoded.Dispose();
                }
                throw;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) {
            ArgumentNullException.ThrowIfNull(buffer);
            Span<short> output = MemoryMarshal.Cast<byte, short>(
                buffer.AsSpan(offset, count)[..(count - count % FrameSize)]
            );
            int framesWritten = 0;
            int channels = ChannelsCount;
            int framesRequested = output.Length / channels;
            while (framesWritten < framesRequested) {
                if (m_readOffset == m_decoder.BufferSampleCount) {
                    if (!DecodeFrame()) {
                        break;
                    }
                }
                int frames = Math.Min(m_decoder.BufferSampleCount - m_readOffset, framesRequested - framesWritten);
                CopySamples(output.Slice(framesWritten * channels, frames * channels), frames);
                m_readOffset += frames;
                m_samplePosition += frames;
                framesWritten += frames;
            }
            return framesWritten * FrameSize;
        }

        void CopySamples(Span<short> output, int frames) {
            int channels = ChannelsCount;
            for (int channel = 0; channel < channels; channel++) {
                ReadOnlySpan<long> samples = m_decoder.BufferSamples[channel].AsSpan(m_readOffset, frames);
                int destination = channel;
                for (int i = 0; i < samples.Length; i++, destination += channels) {
                    long sample = samples[i];
                    output[destination] = (short)(m_sampleShift >= 0 ? sample << m_sampleShift : sample >> -m_sampleShift);
                }
            }
        }

        bool DecodeFrame() {
            if (!m_decoder.DecodeFrame()) {
                return false;
            }
            m_readOffset = 0;
            long nextSample = m_decoder.RunningSampleCount;
            if (nextSample > m_frameOffsets[^1].SamplePosition) {
                m_frameOffsets.Add(new FrameOffset(nextSample, m_decoder.NextFrameBytePosition));
            }
            return true;
        }

        void SeekToSample(long target) {
            long bufferedFrameStart = m_decoder.RunningSampleCount - m_decoder.BufferSampleCount;
            if (target < bufferedFrameStart || target > m_decoder.RunningSampleCount) {
                int index = m_frameOffsets.BinarySearch(new FrameOffset(target, 0));
                Rewind(m_frameOffsets[index >= 0 ? index : ~index - 1]);
            }
            while (m_decoder.RunningSampleCount < target) {
                if (!DecodeFrame()) {
                    throw new EndOfStreamException("FLAC seek reached the end before the requested sample.");
                }
            }
            m_readOffset = (int)(target - (m_decoder.RunningSampleCount - m_decoder.BufferSampleCount));
            m_samplePosition = target;
        }

        void Rewind(FrameOffset frame) {
            m_decoder.SeekToFrame(frame.BytePosition, frame.SamplePosition);
            m_samplePosition = frame.SamplePosition;
            m_readOffset = 0;
        }

        public override StreamingSource Duplicate() {
            m_encoded.TryGetBuffer(out ArraySegment<byte> encoded);
            return new FlacStreamingSource(new MemoryStream(encoded.Array, encoded.Offset, encoded.Count, writable: false, publiclyVisible: true));
        }

        public override void Dispose() => m_decoder.Dispose();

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
