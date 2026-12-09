using System.Reflection;
using System.Runtime.InteropServices;
using NativeFileDialogCore;

namespace Engine.Platform;

sealed class LinuxFileDialogs() : DesktopFileDialogs("xdg-open") {
    internal static void Register() => PlatformFileDialogs.SetHost(new LinuxFileDialogs());

    public override void Initialize() =>
        NativeLibrary.SetDllImportResolver(typeof(Dialog).Assembly, ResolveFileDialogLibrary);

    static nint ResolveFileDialogLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
        name == "nfd64" && NativeLibrary.TryLoad("libnfd", assembly, searchPath, out nint handle) ? handle : 0;
}