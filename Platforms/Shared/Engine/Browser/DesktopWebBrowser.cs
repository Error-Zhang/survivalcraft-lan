using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Engine.Platform;

sealed class DesktopWebBrowser : IWebBrowserLauncher {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => WebBrowserManager.SetLauncher(new DesktopWebBrowser());
#pragma warning restore CA2255

    public void Open(Uri address) {
        using Process process = Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
    }
}
