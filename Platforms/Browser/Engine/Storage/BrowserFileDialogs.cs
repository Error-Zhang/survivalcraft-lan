#pragma warning disable CA1416
using Engine.Browser;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;

namespace Engine.Platform;

sealed class BrowserFileDialogs : IPlatformFileDialogs {
    public bool CanShareFiles => true;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => PlatformFileDialogs.SetHost(new BrowserFileDialogs());
#pragma warning restore CA2255

    public async Task ShareFileAsync(string path, string chooserTitle, string mimeType) {
        using JSObject file = await BrowserInterop.ShowSaveFilePicker(Storage.GetFileName(path), mimeType);
        using Stream stream = Storage.OpenFile(path, OpenFileMode.Read);
        byte[] bytes = new byte[stream.Length];
        await stream.ReadExactlyAsync(bytes);
        await BrowserInterop.SaveBytesToFileHandle(file, bytes);
    }

    public async Task<(Stream, string)> ChooseFileAsync(string title, KeyValuePair<string, string[]>[] filters,
        string defaultPath, OpenFileMode mode) {
        List<string> namesAndExtensions = [];
        List<int> extensionCounts = [];
        if (filters != null) {
            foreach ((string name, string[] extensions) in filters) {
                namesAndExtensions.Add(name);
                namesAndExtensions.AddRange(extensions);
                extensionCounts.Add(extensions.Length);
            }
        }

        JSObject chosen;
        try {
            chosen = await BrowserInterop.ShowOpenFilePicker(namesAndExtensions.ToArray(), extensionCounts.ToArray(), defaultPath);
        }
        catch {
            return (null, null);
        }
        using JSObject file = chosen;
        if (file == null) {
            return (null, null);
        }
        string fileName = BrowserInterop.GetFileName(file);
        if (string.IsNullOrEmpty(fileName)) {
            return (null, null);
        }
        using JSObject bytes = await BrowserInterop.GetFileBytes(file);
        return (new MemoryStream(BrowserInterop.JSObject2ByteArray(bytes)), fileName);
    }
}
