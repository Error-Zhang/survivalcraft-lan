using TextCopy;

namespace Engine;

public static partial class ClipboardManager {
    static partial void ReadText(ref string text) => text = ClipboardService.GetText() ?? string.Empty;

    static partial void WriteText(string text) => ClipboardService.SetText(text);
}
