#pragma warning disable CA1416

namespace Engine.Platform;

sealed class AndroidFileDialogs : IPlatformFileDialogs {
    public bool CanShareFiles => true;
    internal static void Register() => PlatformFileDialogs.SetHost(new AndroidFileDialogs());

    public void OpenExternal(string path, string chooserTitle, string mimeType) =>
        EngineActivity.Current.OpenFile(path, chooserTitle, mimeType);

    public Task ShareFileAsync(string path, string chooserTitle, string mimeType) {
        EngineActivity.Current.ShareFile(Storage.ProcessPath(path, false, false), chooserTitle, mimeType);
        return Task.CompletedTask;
    }

    public Task<(Stream, string)> ChooseFileAsync(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode) => EngineActivity.Current?.ChooseFileAsync(title)
            ?? Task.FromResult<(Stream, string)>((null, null));
}
