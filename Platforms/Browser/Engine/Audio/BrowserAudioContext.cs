using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Engine.Audio;

sealed unsafe class BrowserOpenAlDevice : IOpenAlDevice {
    const int Position = 0x1004;
    const int Looping = 0x1007;
    const int Buffer = 0x1009;
    const int Gain = 0x100A;
    const int SourceState = 0x1010;
    const int BuffersProcessed = 0x1016;
    const int Mono16 = 0x1101;
    const int Stereo16 = 0x1103;

    nint m_device;
    nint m_context;
    bool m_isCurrent;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => Mixer.SetDeviceFactory(Open);
#pragma warning restore CA2255

    static IOpenAlDevice Open() {
        BrowserOpenAlDevice device = new();
        try {
            device.m_device = OAL.alcOpenDevice(null);
            if (device.m_device == 0) {
                Log.Error("Could not create audio device");
                return null;
            }
            device.m_context = OAL.alcCreateContext(device.m_device, null);
            device.m_isCurrent = device.m_context != 0 && OAL.alcMakeContextCurrent(device.m_context);
            if (!device.m_isCurrent) {
                Log.Error("Could not activate audio context");
                return null;
            }
            return device;
        }
        finally {
            if (!device.m_isCurrent) {
                device.Dispose();
            }
        }
    }

    public void Dispose() {
        try {
            if (m_context != 0) {
                nint context = m_context;
                m_context = 0;
                if (m_isCurrent) {
                    m_isCurrent = false;
                    OAL.alcMakeContextCurrent(0);
                }
                OAL.alcDestroyContext(context);
            }
        }
        finally {
            if (m_device != 0) {
                nint device = m_device;
                m_device = 0;
                OAL.alcCloseDevice(device);
            }
        }
    }

    public void DisableDistanceModel() => OAL.alDistanceModel(0);
    public void SetListenerGain(float gain) => OAL.alListenerf(Gain, gain);
    public OpenAlError GetError() => (OpenAlError)OAL.alGetError();
    public uint GenSource() {
        OAL.alGenSources(1, out uint source);
        return source;
    }
    public void DeleteSource(uint source) => OAL.alDeleteSources(1, ref source);
    public void SetSourceProperty(uint source, OpenAlSourceFloat property, float value) =>
        OAL.alSourcef(source, (int)property, value);
    public void SetSourcePosition(uint source, float x, float y, float z) => OAL.alSource3f(source, Position, x, y, z);
    public void SetSourceBuffer(uint source, uint buffer) => OAL.alSourcei(source, Buffer, unchecked((int)buffer));
    public void SetSourceLooping(uint source, bool looping) => OAL.alSourcei(source, Looping, looping ? 1 : 0);
    public OpenAlSourceState GetSourceState(uint source) {
        OAL.alGetSourcei(source, SourceState, out int state);
        return (OpenAlSourceState)state;
    }
    public int GetProcessedBufferCount(uint source) {
        OAL.alGetSourcei(source, BuffersProcessed, out int count);
        return count;
    }
    public void SourcePlay(uint source) => OAL.alSourcePlay(source);
    public void SourcePause(uint source) => OAL.alSourcePause(source);
    public void SourceStop(uint source) => OAL.alSourceStop(source);
    public void SourceRewind(uint source) => OAL.alSourceRewind(source);
    public uint GenBuffer() {
        OAL.alGenBuffers(1, out uint buffer);
        return buffer;
    }
    public void DeleteBuffer(uint buffer) => OAL.alDeleteBuffers(1, ref buffer);

    public void SetBufferData(uint buffer, ReadOnlySpan<byte> samples, int channels, int frequency) {
        fixed (byte* data = samples) {
            OAL.alBufferData(buffer, channels == 1 ? Mono16 : Stereo16, data, samples.Length, frequency);
        }
    }

    public void QueueBuffer(uint source, uint buffer) => OAL.alSourceQueueBuffers(source, 1, &buffer);

    public uint UnqueueBuffer(uint source) {
        uint buffer = 0;
        OAL.alSourceUnqueueBuffers(source, 1, &buffer);
        return buffer;
    }
}