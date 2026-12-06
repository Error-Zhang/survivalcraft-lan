namespace Engine.Platform {
    internal static class FileSystemPath {
        internal static string GetFileName(string path) {
            if (string.IsNullOrEmpty(path)) {
                return string.Empty;
            }
            int num = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
            return num >= 0 ? path.Substring(num + 1) : path;
        }
    }
}