#if BROWSER
using SourceFloat = Engine.Browser.AL.SourceFloat;
using SourceVector3 = Engine.Browser.AL.SourceVector3;
#else
using Silk.NET.OpenAL;
#endif

namespace Engine.Audio;

public abstract class BaseSound : IDisposable {
    readonly Lock m_lock = new();
    volatile SoundState m_state;
    float m_volume = 1f;
    float m_pitch = 1f;
    float m_pan;
    bool m_isLooped;
    bool m_disposeOnStop;

    internal Lock Sync => m_lock;
    internal uint Source { get; private set; }
    public SoundState State => m_state;
    public int ChannelsCount { get; }
    public int SamplingFrequency { get; }

    internal BaseSound(int channels, int frequency) {
        ChannelsCount = channels;
        SamplingFrequency = frequency;
    }

    public float Volume {
        get => m_volume;
        set {
            if (!float.IsFinite(value)) {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            lock (Sync) {
                float clamped = Math.Clamp(value, 0f, 1f);
                if (m_volume != clamped) {
                    m_volume = clamped;
                    SetProperty(SourceFloat.Gain, m_volume);
                }
            }
        }
    }

    public float Pitch {
        get => m_pitch;
        set {
            if (!float.IsFinite(value)) {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            lock (Sync) {
                float clamped = Math.Clamp(value, 0.5f, 2f);
                if (m_pitch != clamped) {
                    m_pitch = clamped;
                    SetProperty(SourceFloat.Pitch, m_pitch);
                }
            }
        }
    }

    public float Pan {
        get => m_pan;
        set {
            if (!float.IsFinite(value)) {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            lock (Sync) {
                if (ChannelsCount == 1) {
                    m_pan = Math.Clamp(value, -1f, 1f);
                    SetPosition(PanPosition);
                }
            }
        }
    }

    public bool IsLooped {
        get => m_isLooped;
        set {
            lock (Sync) {
                if (State == SoundState.Stopped) {
                    m_isLooped = value;
                }
            }
        }
    }

    public bool DisposeOnStop {
        get => m_disposeOnStop;
        set {
            lock (Sync) {
                if (State == SoundState.Stopped) {
                    m_disposeOnStop = value;
                }
            }
        }
    }

    Vector3 PanPosition => m_pan == 0f ? Vector3.Zero : new Vector3(m_pan, 0f, -0.1f);

    internal void InitializeSource(float volume, float pitch, float pan, bool isLooped, bool disposeOnStop) {
        Volume = volume;
        Pitch = pitch;
        Pan = pan;
        m_isLooped = isLooped;
        m_disposeOnStop = disposeOnStop;
        if (Mixer.CanCreateResources) {
            Source = Mixer.AL.GenSource();
            Mixer.CheckALError();
            SetProperty(SourceFloat.Gain, m_volume);
            SetProperty(SourceFloat.Pitch, m_pitch);
        }
    }

    public void Play() => Play(Vector3.Zero);

    public void Play(Vector3 direction) {
        lock (Sync) {
            if (State is not (SoundState.Stopped or SoundState.Paused)) {
                return;
            }
            if (Source == 0) {
                if (m_disposeOnStop) {
                    Dispose();
                }
                return;
            }
            if (State == SoundState.Stopped || direction != Vector3.Zero) {
                SetPosition(direction == Vector3.Zero ? PanPosition : direction);
            }
            m_state = SoundState.Playing;
            InternalPlay();
        }
    }

    public void Pause() {
        lock (Sync) {
            if (State == SoundState.Playing) {
                m_state = SoundState.Paused;
                InternalPause();
            }
        }
    }

    public void Stop() {
        lock (Sync) {
            if (m_disposeOnStop) {
                Dispose();
            }
            else if (State is SoundState.Playing or SoundState.Paused) {
                m_state = SoundState.Stopped;
                InternalStop();
            }
        }
    }

    public void Dispose() {
        lock (Sync) {
            if (State == SoundState.Disposed) {
                return;
            }
            m_state = SoundState.Disposed;
            try {
                InternalDispose();
            }
            finally {
                Mixer.Unregister(this);
            }
        }
    }

    void SetProperty(SourceFloat property, float value) {
        if (Source != 0) {
            Mixer.AL.SetSourceProperty(Source, property, value);
            Mixer.CheckALError();
        }
    }

    void SetPosition(Vector3 position) {
        if (Source != 0) {
            Mixer.AL.SetSourceProperty(Source, SourceVector3.Position, position.X, position.Y, position.Z);
            Mixer.CheckALError();
        }
    }

    internal abstract void InternalPlay();
    internal virtual void InternalPause() {
        Mixer.AL.SourcePause(Source);
        Mixer.CheckALError();
    }
    internal abstract void InternalStop();

    internal virtual void InternalDispose() {
        if (Source != 0) {
            Mixer.AL.SourceStop(Source);
            Mixer.AL.DeleteSource(Source);
            Mixer.CheckALError();
            Source = 0;
        }
    }
}

