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
                    SetProperty(OpenAlSourceFloat.Gain, m_volume);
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
                    SetProperty(OpenAlSourceFloat.Pitch, m_pitch);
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

    internal void InitializeSource(float volume, float pitch, float pan, bool isLooped, bool disposeOnStop, bool createSource) {
        Volume = volume;
        Pitch = pitch;
        Pan = pan;
        m_isLooped = isLooped;
        m_disposeOnStop = disposeOnStop;
        if (createSource && Mixer.CanCreateResources) {
            Source = Mixer.Device.GenSource();
            if (Mixer.CheckALError() != OpenAlError.NoError || Source == 0) {
                throw new InvalidOperationException("Unable to allocate an audio source.");
            }
            SetProperty(OpenAlSourceFloat.Gain, m_volume);
            SetProperty(OpenAlSourceFloat.Pitch, m_pitch);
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

    void SetProperty(OpenAlSourceFloat property, float value) {
        if (Source != 0) {
            Mixer.Device.SetSourceProperty(Source, property, value);
            Mixer.CheckALError();
        }
    }

    void SetPosition(Vector3 position) {
        if (Source != 0) {
            Mixer.Device.SetSourcePosition(Source, position.X, position.Y, position.Z);
            Mixer.CheckALError();
        }
    }

    internal abstract void InternalPlay();
    internal virtual void InternalPause() {
        Mixer.Device.SourcePause(Source);
        Mixer.CheckALError();
    }
    internal abstract void InternalStop();

    internal virtual void InternalDispose() {
        if (Source != 0) {
            uint source = Source;
            Source = 0;
            try {
                Mixer.Device.SourceStop(source);
            }
            finally {
                Mixer.Device.DeleteSource(source);
            }
            Mixer.CheckALError();
        }
    }
}