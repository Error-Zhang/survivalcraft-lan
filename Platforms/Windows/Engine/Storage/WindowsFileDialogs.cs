using System.Diagnostics;

namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void OpenExternalCore(string path, string chooserTitle, string mimeType) {
            ProcessStartInfo start = new("explorer.exe");
            start.ArgumentList.Add(path);
            using Process process = Process.Start(start);
        }
    }
}
