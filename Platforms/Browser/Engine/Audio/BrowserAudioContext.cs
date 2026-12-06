using Engine.Browser;

namespace Engine.Audio;

public static partial class Mixer {
    public static AL AL;
    public static ALContext m_audioContext;

    private static partial bool InitializePlatformAudio() {
        m_audioContext = new ALContext();
        AL ??= new AL();
        return m_audioContext.IsReady;
    }

    private static partial void DisposePlatformAudio() {
        m_audioContext?.Dispose();
        m_audioContext = null;
    }
}
