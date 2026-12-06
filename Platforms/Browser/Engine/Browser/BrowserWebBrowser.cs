using System.Runtime.CompilerServices;
using Engine.Browser;

namespace Engine.Platform;

sealed class BrowserWebBrowser : IWebBrowserLauncher {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => WebBrowserManager.SetLauncher(new BrowserWebBrowser());
#pragma warning restore CA2255

    public void Open(Uri address) => BrowserInterop.OpenUrlInNewTab(address.AbsoluteUri);

    public bool TryOpenRelative(string path) {
        BrowserInterop.OpenUrlInNewTab(path);
        return true;
    }
}
