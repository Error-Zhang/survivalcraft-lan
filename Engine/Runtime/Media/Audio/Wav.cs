using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Engine.Media;

public static class Wav {
    const int FormatChunkSize = 16;
    const int HeaderSize = 44;

    public readonly record struct WavInfo(int ChannelsCount, int SamplingFrequency, int BytesCount);

    public sealed class WavStreamingSource : StreamingSource {
        readonly WavInfo m_info;
        byte[] m_pcm;
        long m_position;

        public WavStreamingSource(Stream stream, bool leaveOpen = false) {
            ArgumentNullException.ThrowIfNull(stream);
            try {
                m_info = ReadInfo(stream);
                if (m_info.BytesCount > Array.MaxLength) {
                    throw new InvalidDataException("WAV samples exceed the supported buffer size.");
                }
                m_pcm = GC.AllocateUninitializedArray<byte>(m_info.BytesCount);
                ReadSamples(stream, m_pcm);
            }
            finally {
                if (!leaveOpen) {
                    stream.Dispose();
                }
            }
        }

        WavStreamingSource(WavInfo info, byte[] pcm) {
            m_info = info;
            m_pcm = pcm;
        }

        public override int ChannelsCount => m_info.ChannelsCount;
        public override int SamplingFrequency => m_info.SamplingFrequency;
        public override long BytesCount => m_info.BytesCount;

        public override long Position {
            get => m_position;
            set {
                ObjectDisposedException.ThrowIf(m_pcm == null, this);
                if (value < 0 || value > BytesCount / (2 * ChannelsCount)) {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }
                m_position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) {
            ObjectDisposedException.ThrowIf(m_pcm == null, this);
            ArgumentNullException.ThrowIfNull(buffer);
            Span<byte> destination = buffer.AsSpan(offset, count);
            int frameSize = 2 * ChannelsCount;
            if (count % frameSize != 0) {
                throw new ArgumentException("Cannot read partial PCM frames.", nameof(count));
            }

            int sourceOffset = (int)(m_position * frameSize);
            int bytesRead = Math.Min(destination.Length, m_pcm.Length - sourceOffset);
            m_pcm.AsSpan(sourceOffset, bytesRead).CopyTo(destination);
            m_position += bytesRead / frameSize;
            return bytesRead;
        }

        public override StreamingSource Duplicate() {
            ObjectDisposedException.ThrowIf(m_pcm == null, this);
            // PCM 数据从构造后只读，每个播放源维护自己的帧游标。
            return new WavStreamingSource(m_info, m_pcm);
        }

        public override void Dispose() => m_pcm = null;
    }

    public static bool IsWavStream(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        long position = stream.Position;
        try {
            Span<byte> signature = stackalloc byte[12];
            return stream.ReadAtLeast(signature, signature.Length, false) == signature.Length
                && HasRiffSignature(signature);
        }
        finally {
            stream.Position = position;
        }
    }

    internal static bool HasRiffSignature(ReadOnlySpan<byte> signature) =>
        signature.Length >= 12 && signature[..4].SequenceEqual("RIFF"u8) && signature[8..12].SequenceEqual("WAVE"u8);

    public static WavInfo GetInfo(Stream stream) => ReadInfo(stream);

    public static StreamingSource Stream(Stream stream) => new WavStreamingSource(stream, leaveOpen: true);

    public static SoundData Load(Stream stream) {
        WavInfo info = ReadInfo(stream);
        SoundData soundData = new(info.ChannelsCount, info.SamplingFrequency, info.BytesCount);
        ReadSamples(stream, MemoryMarshal.AsBytes(soundData.Data.AsSpan()));
        return soundData;
    }

    public static void Save(SoundData soundData, Stream stream) {
        ArgumentNullException.ThrowIfNull(soundData);
        ArgumentNullException.ThrowIfNull(stream);
        short[] samples = soundData.Data ?? throw new ArgumentException("WAV samples are missing.", nameof(soundData));
        int channels = soundData.ChannelsCount;
        int sampleRate = soundData.SamplingFrequency;
        ValidateFormat(channels, sampleRate);
        if (samples.Length % channels != 0) {
            throw new ArgumentException("A WAV stream requires whole PCM frames.", nameof(soundData));
        }

        uint sampleBytes = checked((uint)samples.Length * 2);
        int frameSize = channels * 2;
        Span<byte> header = stackalloc byte[HeaderSize];
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], checked(sampleBytes + HeaderSize - 8));
        "WAVEfmt "u8.CopyTo(header[8..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[16..], FormatChunkSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header[20..], 1);
        BinaryPrimitives.WriteUInt16LittleEndian(header[22..], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], sampleRate * frameSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header[32..], (ushort)frameSize);
        BinaryPrimitives.WriteUInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteUInt32LittleEndian(header[40..], sampleBytes);
        stream.Write(header);
        if (BitConverter.IsLittleEndian) {
            stream.Write(MemoryMarshal.AsBytes(samples.AsSpan()));
        }
        else {
            using BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, leaveOpen: true);
            foreach (short sample in samples) {
                writer.Write(sample);
            }
        }
    }

    static WavInfo ReadInfo(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        Span<byte> header = stackalloc byte[FormatChunkSize];
        stream.ReadExactly(header[..12]);
        if (!HasRiffSignature(header[..12])) {
            throw new InvalidDataException("Invalid WAV header.");
        }

        long remaining = (long)BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) - 4;
        if (remaining < 0 || (stream.CanSeek && remaining > stream.Length - stream.Position)) {
            throw new InvalidDataException("Invalid WAV container length.");
        }

        int channels = 0;
        int sampleRate = 0;
        while (remaining >= 8) {
            stream.ReadExactly(header[..8]);
            long chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
            long paddedLength = chunkLength + (chunkLength & 1);
            remaining -= 8;
            if (paddedLength > remaining) {
                throw new InvalidDataException("WAV chunk extends beyond the RIFF container.");
            }
            remaining -= paddedLength;

            if (header[..4].SequenceEqual("fmt "u8)) {
                if (chunkLength < FormatChunkSize) {
                    throw new InvalidDataException("Incomplete WAV format chunk.");
                }
                stream.ReadExactly(header);
                int encoding = BinaryPrimitives.ReadUInt16LittleEndian(header);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
                int blockAlignment = BinaryPrimitives.ReadUInt16LittleEndian(header[12..]);
                int bitsPerChannel = BinaryPrimitives.ReadUInt16LittleEndian(header[14..]);
                if (encoding != 1 || bitsPerChannel != 16 || blockAlignment != channels * 2) {
                    throw new NotSupportedException("Only 16-bit PCM WAV is supported.");
                }

                ValidateFormat(channels, sampleRate);
                paddedLength -= FormatChunkSize;
            }
            else if (header[..4].SequenceEqual("data"u8)) {
                if (channels == 0 || chunkLength > int.MaxValue || chunkLength % (2 * channels) != 0) {
                    throw new InvalidDataException("WAV data requires a preceding format chunk and whole PCM frames.");
                }
                return new WavInfo(channels, sampleRate, (int)chunkLength);
            }

            SkipChunkBytes(stream, paddedLength);
        }

        throw new InvalidDataException("WAV data chunk is missing.");
    }

    static void SkipChunkBytes(Stream stream, long count) {
        if (stream.CanSeek) {
            stream.Seek(count, SeekOrigin.Current);
            return;
        }
        Span<byte> buffer = stackalloc byte[512];
        while (count > 0) {
            int bytesToRead = (int)Math.Min(count, buffer.Length);
            stream.ReadExactly(buffer[..bytesToRead]);
            count -= bytesToRead;
        }
    }

    static void ValidateFormat(int channels, int sampleRate) {
        if (channels is < 1 or > 2 || sampleRate is < 8000 or > 192000) {
            throw new NotSupportedException("Unsupported WAV channels or sample rate.");
        }
    }

    static void ReadSamples(Stream stream, Span<byte> pcm) {
        stream.ReadExactly(pcm);
        if (!BitConverter.IsLittleEndian) {
            Span<short> samples = MemoryMarshal.Cast<byte, short>(pcm);
            BinaryPrimitives.ReverseEndianness(samples, samples);
        }
    }
}
