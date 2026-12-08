namespace Engine.Media;

// 可选音频编解码器由客户端程序集注册，服务端只保留 WAV 与 FLAC。
public static class AudioCodecRegistry {
    static readonly Lock s_lock = new();
    static readonly Dictionary<SoundFileFormat, Codec> s_codecs = [];

    public static void Register(SoundFileFormat format, Func<Stream, StreamingSource> open) => Register(format, null, open);

    public static void Register(SoundFileFormat format, Func<Stream, bool> probe, Func<Stream, StreamingSource> open) {
        ArgumentNullException.ThrowIfNull(open);
        if (format is SoundFileFormat.Wav or SoundFileFormat.Flac) {
            throw new ArgumentException("WAV 和 FLAC 是引擎内置格式。", nameof(format));
        }
        lock (s_lock) {
            s_codecs[format] = new Codec(probe, open);
        }
    }

    internal static bool Matches(Stream stream, SoundFileFormat format) {
        Codec codec;
        lock (s_lock) {
            if (!s_codecs.TryGetValue(format, out codec)) {
                return false;
            }
        }

        if (codec.Probe == null) {
            return true;
        }
        long position = stream.Position;
        try {
            return codec.Probe(stream);
        }
        finally {
            stream.Position = position;
        }
    }

    internal static StreamingSource Open(Stream stream, SoundFileFormat format) {
        Codec codec;
        lock (s_lock) {
            if (!s_codecs.TryGetValue(format, out codec)) {
                throw new InvalidOperationException("Unsupported sound file format.");
            }
        }
        return codec.Open(stream);
    }

    readonly record struct Codec(Func<Stream, bool> Probe, Func<Stream, StreamingSource> Open);
}
