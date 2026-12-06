#if BROWSER
using ListenerFloat = Engine.Browser.AL.ListenerFloat;
using AudioError = Engine.Browser.AL.AudioError;
using DistanceModel = Engine.Browser.AL.DistanceModelEnum;
#else
using Silk.NET.OpenAL;
#endif

namespace Engine.Audio;

public static partial class Mixer {
    internal static Lock Sync { get; } = new();
    static readonly HashSet<BaseSound> s_sounds = [];
    static readonly HashSet<SoundBuffer> s_buffers = [];
    static readonly HashSet<Sound> s_playing = [];
    static readonly List<Sound> s_polling = [];
    static bool s_closing;
    static bool s_initialized;
    static float s_masterVolume = 1f;

    internal static bool CanCreateResources => s_initialized && !s_closing;
    internal static bool IsClosing => s_closing;


    public static float MasterVolume {
        get => s_masterVolume;
        set {
            if (!float.IsFinite(value)) {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            lock (Sync) {
                float clamped = Math.Clamp(value, 0f, 1f);
                if (clamped == s_masterVolume) {
                    return;
                }
                s_masterVolume = clamped;
                if (CanCreateResources) {
                    AL.SetListenerProperty(ListenerFloat.Gain, s_masterVolume);
                    CheckALError();
                }
            }
        }
    }

    internal static void Initialize() {
        lock (Sync) {
            if (s_initialized || s_closing) {
                return;
            }
            try {
                if (InitializePlatformAudio() && !CheckALErrorFull()) {
                    AL.DistanceModel(DistanceModel.None);
                    AL.SetListenerProperty(ListenerFloat.Gain, s_masterVolume);
                    s_initialized = !CheckALErrorFull();
                }
            }
            finally {
                if (!s_initialized) {
                    DisposePlatformAudio();
                }
            }
        }
    }

    internal static void Dispose() {
        BaseSound[] sounds;
        lock (Sync) {
            if (!s_initialized || s_closing) {
                return;
            }
            s_closing = true;
            sounds = [..s_sounds];
        }

        // 每个音源先退出解码并解绑缓冲，随后才能销毁 OpenAL 上下文。
        foreach (BaseSound sound in sounds) {
            try {
                sound.Dispose();
            }
            catch (Exception exception) {
                Log.Error(exception);
            }
        }
        lock (Sync) {
            try {
                foreach (SoundBuffer buffer in s_buffers.ToArray()) {
                    buffer.Dispose();
                }
            }
            finally {
                s_playing.Clear();
                s_initialized = false;
                s_closing = false;
                DisposePlatformAudio();
            }
        }
    }

    private static partial bool InitializePlatformAudio();
    private static partial void DisposePlatformAudio();

    internal static void Register(BaseSound sound) {
        if (CanCreateResources) {
            s_sounds.Add(sound);
        }
    }

    internal static void Unregister(BaseSound sound) {
        lock (Sync) {
            s_sounds.Remove(sound);
        }
    }

    internal static void Register(SoundBuffer buffer) => s_buffers.Add(buffer);
    internal static void Unregister(SoundBuffer buffer) => s_buffers.Remove(buffer);

    internal static void TrackPlayback(Sound sound, bool playing) {
        lock (Sync) {
            if (playing && !s_closing) {
                s_playing.Add(sound);
            }
            else {
                s_playing.Remove(sound);
            }
        }
    }

    internal static void BeforeFrame() {
        lock (Sync) {
            s_polling.AddRange(s_playing);
        }
        try {
            foreach (Sound sound in s_polling) {
                sound.PollPlayback();
            }
        }
        finally {
            s_polling.Clear();
        }
    }

    internal static void AfterFrame() { }

    public static AudioError CheckALError() {
        if (!s_initialized) {
            return AudioError.NoError;
        }
        AudioError error = AL.GetError();
        if (error != AudioError.NoError) {
            Log.Error($"OPENAL ERROR: {error}");
        }
        return error;
    }

    public static bool CheckALErrorFull() {
        try {
            AudioError error = AL.GetError();
            if (error == AudioError.NoError) {
                return false;
            }
            Log.Error($"OPENAL ERROR: {error}");
        }
        catch (Exception exception) {
            Log.Error($"Unable to load OPENAL: {exception}");
        }
        return true;
    }
}

