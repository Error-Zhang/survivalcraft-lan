using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NativeFileDialogCore;

namespace Engine.Platform;

sealed class LinuxFileDialogs() : DesktopFileDialogs("xdg-open") {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => PlatformFileDialogs.SetHost(new LinuxFileDialogs());
#pragma warning restore CA2255

    public override void Initialize() =>
        NativeLibrary.SetDllImportResolver(typeof(Dialog).Assembly, ResolveFileDialogLibrary);

    static nint ResolveFileDialogLibrary(string name, Assembly assembly, DllImportSearchPath? searchPath) =>
        name == "nfd64" && NativeLibrary.TryLoad("libnfd", assembly, searchPath, out nint handle) ? handle : 0;
}