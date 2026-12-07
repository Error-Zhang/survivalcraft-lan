namespace Engine.Platform;

public interface IPlatformFileDialogs {
    bool CanShareFiles => false;

    void Initialize() { }

    // 打开外部应用时接收解析后的路径，分享时接收 Storage 支持的原路径。
    void OpenExternal(string path, string chooserTitle, string mimeType) { }

    Task ShareFileAsync(string path, string chooserTitle, string mimeType) => Task.CompletedTask;

    Task<(Stream, string)> ChooseFileAsync(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode);
}

public static class PlatformFileDialogs {
    static readonly Task<(Stream, string)> s_noSelection = Task.FromResult<(Stream, string)>((null, null));
    static volatile IPlatformFileDialogs s_host;

    public static bool CanShareFiles => s_host?.CanShareFiles ?? false;

    public static void SetHost(IPlatformFileDialogs host) {
        ArgumentNullException.ThrowIfNull(host);
        s_host = host;
    }

    internal static void Initialize() => s_host?.Initialize();

    internal static void OpenExternal(string path, string chooserTitle, string mimeType) =>
        s_host?.OpenExternal(path, chooserTitle, mimeType);

    internal static Task ShareFileAsync(string path, string chooserTitle, string mimeType) =>
        s_host?.ShareFileAsync(path, chooserTitle, mimeType) ?? Task.CompletedTask;

    internal static Task<(Stream, string)> ChooseFileAsync(string title,
        KeyValuePair<string, string[]>[] filters, string defaultPath, OpenFileMode mode) {
        if (mode is not OpenFileMode.Read and not OpenFileMode.ReadWrite) {
            return Task.FromException<(Stream, string)>(new ArgumentOutOfRangeException(nameof(mode)));
        }
        return s_host?.ChooseFileAsync(title, filters, defaultPath, mode) ?? s_noSelection;
    }
}
