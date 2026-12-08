using Engine.Media;

namespace Engine.Audio.Codecs;

public static class AudioCodecs {
    static readonly Lock s_lock = new();
    static bool s_registered;

    // 客户端宿主在初始化音频设备前显式调用，服务端不会加载这个程序集。
    public static void RegisterBuiltIn() {
        lock (s_lock) {
            if (s_registered) {
                return;
            }
            AudioCodecRegistry.Register(SoundFileFormat.Ogg, static stream => new Ogg.OggStreamingSource(stream));
            AudioCodecRegistry.Register(SoundFileFormat.Mp3, Mp3.IsMp3Stream, static stream => new Mp3.Mp3StreamingSource(stream));
            s_registered = true;
        }
    }
}
