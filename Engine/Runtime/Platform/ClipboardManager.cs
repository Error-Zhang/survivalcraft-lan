namespace Engine;

public static partial class ClipboardManager {
    public static string ClipboardString {
        get {
            string text = string.Empty;
            ReadText(ref text);
            return text;
        }
        set => WriteText(value ?? string.Empty);
    }

    static partial void ReadText(ref string text);
    static partial void WriteText(string text);
}
