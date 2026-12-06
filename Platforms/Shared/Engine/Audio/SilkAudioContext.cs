using Silk.NET.OpenAL;

namespace Engine.Audio;

public static unsafe partial class Mixer {
    public static AL AL;
    public static ALContext m_audioContext;
    static Device* m_device;
    static Context* m_context;

    private static partial bool InitializePlatformAudio() {
#if !MOBILE
        string executablePath = RunPath.GetExecutablePath();
        string baseDirectory = Path.GetDirectoryName(executablePath == "" ? RunPath.GetEntryPath() : executablePath);
        Environment.SetEnvironmentVariable(
            "PATH",
            $"{baseDirectory}{Path.PathSeparator}{RunPath.GetEnvironmentPath()}",
            EnvironmentVariableTarget.Process
        );
#endif
        m_audioContext = ALContext.GetApi();
        AL ??= AL.GetApi();
        m_device = m_audioContext.OpenDevice("");
        if (m_device == null) {
            Log.Error("Could not create audio device");
            return false;
        }
        m_context = m_audioContext.CreateContext(m_device, null);
        if (m_context == null || !m_audioContext.MakeContextCurrent(m_context)) {
            Log.Error("Could not activate audio context");
            return false;
        }
        return true;
    }

    private static partial void DisposePlatformAudio() {
        if (m_audioContext == null) {
            return;
        }
        if (m_context != null) {
            if (m_audioContext.GetCurrentContext() == m_context) {
                m_audioContext.MakeContextCurrent((Context*)null);
            }
            m_audioContext.DestroyContext(m_context);
            m_context = null;
        }
        if (m_device != null) {
            m_audioContext.CloseDevice(m_device);
            m_device = null;
        }
        m_audioContext.Dispose();
        m_audioContext = null;
    }
}
