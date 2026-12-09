
namespace Engine.Platform;

sealed class WindowsFileDialogs() : DesktopFileDialogs("explorer.exe") {
    protected override string FormatExtension(string extension) =>
        extension?.StartsWith('.') == true ? $"*{extension}" : extension;
    internal static void Register() => PlatformFileDialogs.SetHost(new WindowsFileDialogs());
}
