using System.Diagnostics;

namespace Engine.Platform;

sealed class DesktopWebBrowser : IWebBrowserLauncher {
    internal static void Register() => WebBrowserManager.SetLauncher(new DesktopWebBrowser());

    public void Open(Uri address) {
        using Process process = Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
    }
}
