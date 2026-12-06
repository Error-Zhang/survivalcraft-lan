#if BROWSER
using SourceInteger = Engine.Browser.AL.SourceInteger;
using SourceBoolean = Engine.Browser.AL.SourceBoolean;
using GetSourceInteger = Engine.Browser.AL.GetSourceInteger;
using SourceState = Engine.Browser.AL.SourceState;
#else
using Silk.NET.OpenAL;
#endif

namespace Engine.Audio;

public class Sound : BaseSound {
    public SoundBuffer SoundBuffer { get; private set; }

    public Sound(SoundBuffer soundBuffer,
        float volume = 1f,
        float pitch = 1f,
        float pan = 0f,
        bool isLooped = false,
        bool disposeOnStop = false)
        : base((soundBuffer ?? throw new ArgumentNullException(nameof(soundBuffer))).ChannelsCount, soundBuffer.SamplingFrequency) {
        lock (Mixer.Sync) {
            if (Mixer.IsClosing) {
                throw new InvalidOperationException("Audio is shutting down.");
            }
            soundBuffer.Acquire();
            SoundBuffer = soundBuffer;
            try {
                InitializeSource(volume, pitch, pan, isLooped, disposeOnStop);
                if (Source != 0) {
                    Mixer.AL.SetSourceProperty(Source, SourceInteger.Buffer, unchecked((int)soundBuffer.Handle));
                    if (Mixer.CheckALError() != 0) {
                        throw new InvalidOperationException("Unable to attach the sound buffer.");
                    }
                }
                Mixer.Register(this);
            }
            catch {
                Dispose();
                throw;
            }
        }
    }

    internal override void InternalPlay() {
        Mixer.AL.SetSourceProperty(Source, SourceBoolean.Looping, IsLooped);
        Mixer.AL.SourcePlay(Source);
        Mixer.CheckALError();
        Mixer.TrackPlayback(this, true);
    }

    internal override void InternalPause() {
        base.InternalPause();
        Mixer.TrackPlayback(this, false);
    }

    internal override void InternalStop() {
        Mixer.AL.SourceRewind(Source);
        Mixer.CheckALError();
        Mixer.TrackPlayback(this, false);
    }

    internal void PollPlayback() {
        lock (Sync) {
            if (State == SoundState.Playing) {
                Mixer.AL.GetSourceProperty(Source, GetSourceInteger.SourceState, out int sourceState);
                if (sourceState == (int)SourceState.Stopped) {
                    Stop();
                }
            }
        }
    }

    internal override void InternalDispose() {
        try {
            base.InternalDispose();
        }
        finally {
            Mixer.TrackPlayback(this, false);
            SoundBuffer?.Release();
            SoundBuffer = null;
        }
    }
}

