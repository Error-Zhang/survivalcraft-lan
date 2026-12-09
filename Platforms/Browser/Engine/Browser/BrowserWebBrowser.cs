using Engine.Browser;

namespace Engine.Platform;

sealed class BrowserWebBrowser : IWebBrowserLauncher {
    internal static void Register() => WebBrowserManager.SetLauncher(new BrowserWebBrowser());

    public void Open(Uri address) => BrowserInterop.OpenUrlInNewTab(address.AbsoluteUri);

    public bool TryOpenRelative(string path) {
        BrowserInterop.OpenUrlInNewTab(path);
        return true;
    }
}
