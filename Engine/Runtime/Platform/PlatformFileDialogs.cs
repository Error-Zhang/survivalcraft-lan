namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        internal static void Initialize() => InitializeCore();

        internal static void OpenExternal(string path, string chooserTitle, string mimeType) =>
            OpenExternalCore(path, chooserTitle, mimeType);

        internal static Task ShareFileAsync(string path, string chooserTitle, string mimeType) {
            Task pending = Task.CompletedTask;
            ShareFileCore(path, chooserTitle, mimeType, ref pending);
            return pending;
        }

        internal static Task<(Stream, string)> ChooseFileAsync(string title,
            KeyValuePair<string, string[]>[] filters, string defaultPath, OpenFileMode mode) {
            if (mode is not OpenFileMode.Read and not OpenFileMode.ReadWrite) {
                return Task.FromException<(Stream, string)>(new ArgumentOutOfRangeException(nameof(mode)));
            }
            Task<(Stream, string)> pending = Task.FromResult<(Stream, string)>((null, null));
            ChooseFileCore(title, filters, defaultPath, mode, ref pending);
            return pending;
        }

        static partial void InitializeCore();

        static partial void OpenExternalCore(string path, string chooserTitle, string mimeType);

        static partial void ShareFileCore(string path, string chooserTitle, string mimeType, ref Task pending);

        static partial void ChooseFileCore(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode, ref Task<(Stream, string)> pending);
    }
}
