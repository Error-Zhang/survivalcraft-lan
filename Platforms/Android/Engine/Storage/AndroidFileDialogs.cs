#pragma warning disable CA1416

namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void OpenExternalCore(string path, string chooserTitle, string mimeType) =>
            Window.Activity.OpenFile(path, chooserTitle, mimeType);

        static partial void ShareFileCore(string path, string chooserTitle, string mimeType, ref Task pending) =>
            Window.Activity.ShareFile(Storage.ProcessPath(path, false, false), chooserTitle, mimeType);

        static partial void ChooseFileCore(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode, ref Task<(Stream, string)> pending) =>
            pending = Window.Activity.ChooseFileAsync(title);
    }
}
