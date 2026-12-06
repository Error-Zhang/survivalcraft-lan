namespace Engine.Audio;

public static class Mixer {
    internal static Lock Sync { get; } = new();
    static readonly HashSet<BaseSound> s_sounds = [];
    static readonly HashSet<SoundBuffer> s_buffers = [];
    static readonly HashSet<Sound> s_playing = [];
    static readonly List<Sound> s_polling = [];
    static bool s_closing;
    static Func<IOpenAlDevice> s_deviceFactory;
    static IOpenAlDevice s_device;
    static float s_masterVolume = 1f;

    internal static IOpenAlDevice Device => s_device;
    internal static bool CanCreateResources => s_device != null && !s_closing;
    internal static bool IsClosing => s_closing;

    public static void SetDeviceFactory(Func<IOpenAlDevice> factory) {
        ArgumentNullException.ThrowIfNull(factory);
        lock (Sync) {
            if (s_device != null || s_closing) {
                throw new InvalidOperationException("音频设备正在使用。");
            }
            s_deviceFactory = factory;
        }
    }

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
                    s_device.SetListenerGain(s_masterVolume);
                    CheckALError();
                }
            }
        }
    }

    internal static void Initialize() {
        lock (Sync) {
            if (s_device != null || s_closing || s_deviceFactory == null) {
                return;
            }
            IOpenAlDevice device = null;
            try {
                device = s_deviceFactory();
                if (device == null || CheckDeviceError(device) != OpenAlError.NoError) {
                    return;
                }
                device.DisableDistanceModel();
                device.SetListenerGain(s_masterVolume);
                if (CheckDeviceError(device) == OpenAlError.NoError) {
                    s_device = device;
                    device = null;
                }
            }
            catch (Exception exception) {
                Log.Error($"Unable to load OpenAL: {exception}");
            }
            finally {
                device?.Dispose();
            }
        }
    }

    internal static void Dispose() {
        BaseSound[] sounds;
        lock (Sync) {
            if (s_device == null || s_closing) {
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
                    try {
                        buffer.Dispose();
                    }
                    catch (Exception exception) {
                        Log.Error(exception);
                    }
                }
            }
            finally {
                IOpenAlDevice device = s_device;
                s_device = null;
                s_buffers.Clear();
                s_playing.Clear();
                try {
                    device.Dispose();
                }
                finally {
                    s_closing = false;
                }
            }
        }
    }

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

    public static OpenAlError CheckALError() =>
        s_device is { } device ? CheckDeviceError(device) : OpenAlError.NoError;

    static OpenAlError CheckDeviceError(IOpenAlDevice device) {
        OpenAlError error = device.GetError();
        if (error != OpenAlError.NoError) {
            Log.Error($"OPENAL ERROR: {error}");
        }
        return error;
    }
}