namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void ChooseFileCore(string title, KeyValuePair<string, string[]>[] filters,
            string defaultPath, OpenFileMode mode, ref Task<(Stream, string)> pending) =>
            pending = Task.FromException<(Stream, string)>(new PlatformNotSupportedException("当前 iOS 宿主未提供文件选择器。"));
    }
}
