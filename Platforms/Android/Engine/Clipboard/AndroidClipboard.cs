using Android.Content;

namespace Engine;

public static partial class ClipboardManager {
    static partial void ReadText(ref string text) {
        var activity = Window.Activity;
        if (activity?.GetSystemService(Context.ClipboardService) is Android.Content.ClipboardManager clipboard
            && clipboard.PrimaryClip is { ItemCount: > 0 } clip) {
            text = clip.GetItemAt(0)?.CoerceToText(activity) ?? string.Empty;
        }
    }

    static partial void WriteText(string text) {
        if (Window.Activity?.GetSystemService(Context.ClipboardService) is Android.Content.ClipboardManager clipboard) {
            using ClipData clip = ClipData.NewPlainText(string.Empty, text);
            clipboard.PrimaryClip = clip;
        }
    }
}
