using System.Runtime.CompilerServices;
using Silk.NET.OpenAL;

namespace Engine.Audio;

sealed unsafe class SilkOpenAlDevice : IOpenAlDevice {
#if !MOBILE
    static bool s_nativeSearchPathPrepared;
#endif
    AL m_al;
    ALContext m_alContext;
    Device* m_device;
    Context* m_context;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => Mixer.SetDeviceFactory(Open);
#pragma warning restore CA2255

    static IOpenAlDevice Open() {
#if !MOBILE
        if (!s_nativeSearchPathPrepared) {
            string executablePath = RunPath.GetExecutablePath();
            string baseDirectory = Path.GetDirectoryName(executablePath == "" ? RunPath.GetEntryPath() : executablePath);
            Environment.SetEnvironmentVariable(
                "PATH",
                $"{baseDirectory}{Path.PathSeparator}{RunPath.GetEnvironmentPath()}",
                EnvironmentVariableTarget.Process
            );
            s_nativeSearchPathPrepared = true;
        }
#endif
        SilkOpenAlDevice device = new();
        bool opened = false;
        try {
            device.m_alContext = ALContext.GetApi();
            device.m_al = AL.GetApi();
            device.m_device = device.m_alContext.OpenDevice("");
            if (device.m_device == null) {
                Log.Error("Could not create audio device");
                return null;
            }
            device.m_context = device.m_alContext.CreateContext(device.m_device, null);
            opened = device.m_context != null && device.m_alContext.MakeContextCurrent(device.m_context);
            if (!opened) {
                Log.Error("Could not activate audio context");
                return null;
            }
            return device;
        }
        finally {
            if (!opened) {
                device.Dispose();
            }
        }
    }

    public void Dispose() {
        try {
            if (m_context != null) {
                Context* context = m_context;
                m_context = null;
                if (m_alContext.GetCurrentContext() == context) {
                    m_alContext.MakeContextCurrent((Context*)null);
                }
                m_alContext.DestroyContext(context);
            }
        }
        finally {
            try {
                if (m_device != null) {
                    Device* device = m_device;
                    m_device = null;
                    m_alContext.CloseDevice(device);
                }
            }
            finally {
                m_alContext?.Dispose();
                m_alContext = null;
                m_al?.Dispose();
                m_al = null;
            }
        }
    }

    public void DisableDistanceModel() => m_al.DistanceModel(DistanceModel.None);
    public void SetListenerGain(float gain) => m_al.SetListenerProperty(ListenerFloat.Gain, gain);
    public OpenAlError GetError() => (OpenAlError)m_al.GetError();
    public uint GenSource() => m_al.GenSource();
    public void DeleteSource(uint source) => m_al.DeleteSource(source);
    public void SetSourceProperty(uint source, OpenAlSourceFloat property, float value) =>
        m_al.SetSourceProperty(source, (SourceFloat)property, value);
    public void SetSourcePosition(uint source, float x, float y, float z) =>
        m_al.SetSourceProperty(source, SourceVector3.Position, x, y, z);
    public void SetSourceBuffer(uint source, uint buffer) =>
        m_al.SetSourceProperty(source, SourceInteger.Buffer, unchecked((int)buffer));
    public void SetSourceLooping(uint source, bool looping) =>
        m_al.SetSourceProperty(source, SourceBoolean.Looping, looping);
    public OpenAlSourceState GetSourceState(uint source) {
        m_al.GetSourceProperty(source, GetSourceInteger.SourceState, out int state);
        return (OpenAlSourceState)state;
    }
    public int GetProcessedBufferCount(uint source) {
        m_al.GetSourceProperty(source, GetSourceInteger.BuffersProcessed, out int count);
        return count;
    }
    public void SourcePlay(uint source) => m_al.SourcePlay(source);
    public void SourcePause(uint source) => m_al.SourcePause(source);
    public void SourceStop(uint source) => m_al.SourceStop(source);
    public void SourceRewind(uint source) => m_al.SourceRewind(source);
    public uint GenBuffer() => m_al.GenBuffer();
    public void DeleteBuffer(uint buffer) => m_al.DeleteBuffer(buffer);

    public void SetBufferData(uint buffer, ReadOnlySpan<byte> samples, int channels, int frequency) {
        fixed (byte* data = samples) {
            m_al.BufferData(buffer, channels == 1 ? BufferFormat.Mono16 : BufferFormat.Stereo16, data, samples.Length, frequency);
        }
    }

    public void QueueBuffer(uint source, uint buffer) => m_al.SourceQueueBuffers(source, 1, &buffer);

    public uint UnqueueBuffer(uint source) {
        uint buffer = 0;
        m_al.SourceUnqueueBuffers(source, 1, &buffer);
        return buffer;
    }
}