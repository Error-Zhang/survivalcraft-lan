#pragma warning disable CA1416
using System.Runtime.CompilerServices;

namespace Engine.Platform;

sealed class AndroidFileDialogs : IPlatformFileDialogs {
    public bool CanShareFiles => true;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => PlatformFileDialogs.SetHost(new AndroidFileDialogs());
#pragma warning restore CA2255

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
