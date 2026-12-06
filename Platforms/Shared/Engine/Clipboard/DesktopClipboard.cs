using System.Runtime.CompilerServices;
using TextCopy;

namespace Engine.Platform;

sealed class DesktopClipboard : IClipboardBackend {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => ClipboardManager.SetBackend(new DesktopClipboard());
#pragma warning restore CA2255

    public string ReadText() => ClipboardService.GetText() ?? string.Empty;

    public void WriteText(string text) => ClipboardService.SetText(text);
}
