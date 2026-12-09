using TextCopy;

namespace Engine.Platform;

sealed class DesktopClipboard : IClipboardBackend {
    internal static void Register() => ClipboardManager.SetBackend(new DesktopClipboard());

    public string ReadText() => ClipboardService.GetText() ?? string.Empty;

    public void WriteText(string text) => ClipboardService.SetText(text);
}
