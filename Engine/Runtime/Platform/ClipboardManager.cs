using Engine.Platform;

namespace Engine;

public static class ClipboardManager {
    static volatile IClipboardBackend s_backend;

    public static void SetBackend(IClipboardBackend backend) {
        ArgumentNullException.ThrowIfNull(backend);
        s_backend = backend;
    }

    public static string ClipboardString {
        get => s_backend?.ReadText() ?? string.Empty;
        set => s_backend?.WriteText(value ?? string.Empty);
    }
}
