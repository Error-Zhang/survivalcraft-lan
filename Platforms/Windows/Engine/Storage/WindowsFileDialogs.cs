using System.Runtime.CompilerServices;

namespace Engine.Platform;

sealed class WindowsFileDialogs() : DesktopFileDialogs("explorer.exe") {
    protected override string FormatExtension(string extension) =>
        extension?.StartsWith('.') == true ? $"*{extension}" : extension;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => PlatformFileDialogs.SetHost(new WindowsFileDialogs());
#pragma warning restore CA2255
}
