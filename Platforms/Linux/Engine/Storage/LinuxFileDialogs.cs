using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using NativeFileDialogCore;

namespace Engine.Platform {
    internal static partial class PlatformFileDialogs {
        static partial void InitializeCore() =>
            NativeLibrary.SetDllImportResolver(typeof(Dialog).Assembly, ResolveFileDialogLibrary);

        static nint ResolveFileDialogLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
            name == "nfd64" && NativeLibrary.TryLoad("libnfd", assembly, searchPath, out nint handle) ? handle : 0;

        static partial void OpenExternalCore(string path, string chooserTitle, string mimeType) {
            ProcessStartInfo start = new("xdg-open");
            start.ArgumentList.Add(path);
            using Process process = Process.Start(start);
        }
    }
}
