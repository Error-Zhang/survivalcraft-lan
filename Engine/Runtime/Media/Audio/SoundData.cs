using System.Buffers;
using NAudio.Wave;

namespace Engine.Media;

public class SoundData {
    const int SignatureSize = 12;

    public int ChannelsCount { get; set; }
    public int SamplingFrequency { get; set; }
    public short[] Data { get; set; }

    public SoundData(int channelsCount, int samplingFrequency, int bytesCount) {
        if (channelsCount is < 1 or > 2) {
            throw new ArgumentOutOfRangeException(nameof(channelsCount));
        }
        if (samplingFrequency is < 8000 or > 192000) {
            throw new ArgumentOutOfRangeException(nameof(samplingFrequency));
        }
        if (bytesCount < 0 || bytesCount % (2 * channelsCount) != 0) {
            throw new ArgumentOutOfRangeException(nameof(bytesCount));
        }
        ChannelsCount = channelsCount;
        SamplingFrequency = samplingFrequency;
        Data = new short[bytesCount / 2];
    }

    public static SoundFileFormat DetermineFileFormat(string extension) {
        ArgumentNullException.ThrowIfNull(extension);
        if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase)) {
            return SoundFileFormat.Wav;
        }
        if (extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase)) {
            return SoundFileFormat.Ogg;
        }
        if (extension.Equals(".flac", StringComparison.OrdinalIgnoreCase)) {
            return SoundFileFormat.Flac;
        }
        if (extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)) {
            return SoundFileFormat.Mp3;
        }
        throw UnsupportedFormat();
    }

    public static SoundFileFormat DetermineFileFormat(Stream stream) {
        ArgumentNullException.ThrowIfNull(stream);
        long start = stream.Position;
        try {
            Span<byte> signature = stackalloc byte[SignatureSize];
            int length = stream.ReadAtLeast(signature, signature.Length, false);
            ReadOnlySpan<byte> prefix = signature[..length];
            if (Wav.HasRiffSignature(prefix)) {
                return SoundFileFormat.Wav;
            }
            if (prefix.StartsWith("OggS"u8)) {
                return SoundFileFormat.Ogg;
            }
            if (prefix.StartsWith("fLaC"u8)) {
                return SoundFileFormat.Flac;
            }
            if (TryGetTagLength(prefix, out int tagLength)) {
                if (tagLength > stream.Length - start) {
                    throw UnsupportedFormat();
                }
                stream.Position = start + tagLength;
                Span<byte> afterTag = signature[..4];
                length = stream.ReadAtLeast(afterTag, afterTag.Length, false);
                if (afterTag[..length].StartsWith("fLaC"u8)) {
                    return SoundFileFormat.Flac;
                }
                return SoundFileFormat.Mp3;
            }
            if (HasMpegFrameSync(prefix)) {
                stream.Position = start;
                if (Mp3Frame.LoadFromStream(stream, readData: false) != null) {
                    return SoundFileFormat.Mp3;
                }
            }
            throw UnsupportedFormat();
        }
        finally {
            stream.Position = start;
        }
    }

    public static StreamingSource Stream(Stream stream, SoundFileFormat format) => ReadAudio(stream, format, OpenDecoder);

    public static StreamingSource Stream(string fileName, SoundFileFormat format) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Stream(stream, format);
    }

    public static StreamingSource Stream(Stream stream) => ReadAudio(stream, null, OpenDecoder);

    public static StreamingSource Stream(string fileName) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Stream(stream);
    }

    public static SoundData Load(Stream stream, SoundFileFormat format) => ReadAudio(stream, format, Decode);

    public static SoundData Load(string fileName, SoundFileFormat format) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Load(stream, format);
    }

    public static SoundData Load(Stream stream) => ReadAudio(stream, null, Decode);

    public static SoundData Load(string fileName) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Read);
        return Load(stream);
    }

    public static void Save(SoundData soundData, Stream stream, SoundFileFormat format) {
        if (format != SoundFileFormat.Wav) {
            throw UnsupportedFormat();
        }
        Wav.Save(soundData, stream);
    }

    public static void Save(SoundData soundData, string fileName, SoundFileFormat format) {
        using Stream stream = Storage.OpenFile(fileName, OpenFileMode.Create);
        Save(soundData, stream, format);
    }

    public static void StereoToMono(SoundData soundData) {
        ArgumentNullException.ThrowIfNull(soundData);
        if (soundData.ChannelsCount != 2) {
            throw new InvalidOperationException("SoundData is not stereo.");
        }
        short[] samples = soundData.Data;
        short[] mono = new short[samples.Length / 2];
        for (int i = 0; i < mono.Length; i++) {
            mono[i] = (short)((samples[2 * i] + samples[2 * i + 1]) / 2);
        }
        soundData.ChannelsCount = 1;
        soundData.Data = mono;
    }

    static T ReadAudio<T>(Stream stream, SoundFileFormat? format, Func<Stream, SoundFileFormat, T> read) {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream.CanSeek) {
            SoundFileFormat detected = format ?? DetermineFileFormat(stream);
            if (detected == SoundFileFormat.Wav || stream.Position == 0) {
                return read(stream, detected);
            }

            // 压缩解码器以零为起点，窗口把当前流位置映射为解码器的零点。
            using PeekStream window = new(stream, 0, leaveOpen: true);
            return read(window, detected);
        }

        if (format == SoundFileFormat.Wav) {
            return read(stream, SoundFileFormat.Wav);
        }

        using PeekStream prefix = new(stream, format.HasValue ? 0 : SignatureSize, leaveOpen: true);
        ReadOnlySpan<byte> signature = prefix.InitialBytes;
        if (Wav.HasRiffSignature(signature)) {
            return read(prefix, SoundFileFormat.Wav);
        }
        if (format == null && !signature.StartsWith("OggS"u8) && !signature.StartsWith("fLaC"u8)
            && !TryGetTagLength(signature, out _) && !HasMpegFrameSync(signature)) {
            throw UnsupportedFormat();
        }

        // 现有压缩解码器依赖 Seek，对前向流先建立可寻址副本。
        using MemoryStream encoded = new();
        prefix.CopyTo(encoded);
        encoded.Position = 0;
        return read(encoded, format ?? DetermineFileFormat(encoded));
    }

    static StreamingSource OpenDecoder(Stream stream, SoundFileFormat format) => format switch {
        SoundFileFormat.Wav => Wav.Stream(stream),
        SoundFileFormat.Ogg => Ogg.Stream(stream),
        SoundFileFormat.Flac => OpenFlac(stream),
        SoundFileFormat.Mp3 => Mp3.Stream(stream),
        _ => throw UnsupportedFormat()
    };

    static StreamingSource OpenFlac(Stream stream) {
#if IOS
        // iOS 解码源保留底层流以支持 Duplicate，传入独立的副本。
        MemoryStream owned = new();
        try {
            stream.CopyTo(owned);
            owned.Position = 0;
            return Flac.Stream(owned);
        }
        catch {
            owned.Dispose();
            throw;
        }
#else
        return Flac.Stream(stream);
#endif
    }

    static SoundData Decode(Stream stream, SoundFileFormat format) {
        if (format == SoundFileFormat.Wav) {
            return Wav.Load(stream);
        }

        using StreamingSource source = OpenDecoder(stream, format);
        if (source.BytesCount < 0 || source.BytesCount > int.MaxValue) {
            throw new InvalidDataException("Decoded sound exceeds the supported buffer size.");
        }
        int bytesExpected = (int)source.BytesCount;
        SoundData sound = new(source.ChannelsCount, source.SamplingFrequency, bytesExpected);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(8192);
        try {
            int offset = 0;
            while (offset < bytesExpected) {
                int count = Math.Min(8192, bytesExpected - offset);
                int read = source.Read(buffer, 0, count);
                if (read == 0) {
                    throw new EndOfStreamException("Decoded sound ended before its declared length.");
                }
                Buffer.BlockCopy(buffer, 0, sound.Data, offset, read);
                offset += read;
            }
            return sound;
        }
        finally {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    static bool HasMpegFrameSync(ReadOnlySpan<byte> prefix) =>
        prefix.Length >= 4 && prefix[0] == 0xff && (prefix[1] & 0xe0) == 0xe0;
    static bool TryGetTagLength(ReadOnlySpan<byte> header, out int tagLength) {
        tagLength = 0;
        if (header.Length < 10 || !header.StartsWith("ID3"u8) || header[3] is < 2 or > 4) {
            return false;
        }
        foreach (byte item in header[6..10]) {
            if ((item & 0x80) != 0) {
                return false;
            }
            tagLength = (tagLength << 7) | item;
        }
        tagLength += header[3] == 4 && (header[5] & 0x10) != 0 ? 20 : 10;
        return true;
    }

    static InvalidOperationException UnsupportedFormat() => new("Unsupported sound file format.");
}
