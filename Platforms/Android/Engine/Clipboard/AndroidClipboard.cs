using Android.Content;

namespace Engine.Platform;

sealed class AndroidClipboard : IClipboardBackend {
    internal static void Register() => ClipboardManager.SetBackend(new AndroidClipboard());

    public string ReadText() {
        EngineActivity activity = EngineActivity.Current;
        if (activity?.GetSystemService(Context.ClipboardService) is Android.Content.ClipboardManager clipboard
            && clipboard.PrimaryClip is { ItemCount: > 0 } clip) {
            return clip.GetItemAt(0)?.CoerceToText(activity) ?? string.Empty;
        }
        return string.Empty;
    }

    public void WriteText(string text) {
        if (EngineActivity.Current?.GetSystemService(Context.ClipboardService) is Android.Content.ClipboardManager clipboard) {
            using ClipData clip = ClipData.NewPlainText(string.Empty, text);
            clipboard.PrimaryClip = clip;
        }
    }
}
