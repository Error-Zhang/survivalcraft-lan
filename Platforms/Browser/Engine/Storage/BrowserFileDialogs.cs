#pragma warning disable CA1416
using Engine.Browser;
using System.Runtime.InteropServices.JavaScript;

namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void ShareFileCore(string path, string chooserTitle, string mimeType, ref Task pending) =>
            pending = SaveBrowserFileAsync(path, mimeType);

        static async Task SaveBrowserFileAsync(string path, string mimeType) {
            using JSObject file = await BrowserInterop.ShowSaveFilePicker(FileSystemPath.GetFileName(path), mimeType);
            using Stream stream = Storage.OpenFile(path, OpenFileMode.Read);
            byte[] bytes = new byte[stream.Length];
            await stream.ReadExactlyAsync(bytes);
            await BrowserInterop.SaveBytesToFileHandle(file, bytes);
        }

        static partial void ChooseFileCore(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode, ref Task<(Stream, string)> pending) =>
            pending = ChooseBrowserFileAsync(filters, defaultPath);

        static async Task<(Stream, string)> ChooseBrowserFileAsync(KeyValuePair<string, string[]>[] filters, string defaultPath) {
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
}
