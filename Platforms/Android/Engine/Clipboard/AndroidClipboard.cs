using System.Runtime.CompilerServices;
using Android.Content;

namespace Engine.Platform;

sealed class AndroidClipboard : IClipboardBackend {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => ClipboardManager.SetBackend(new AndroidClipboard());
#pragma warning restore CA2255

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
