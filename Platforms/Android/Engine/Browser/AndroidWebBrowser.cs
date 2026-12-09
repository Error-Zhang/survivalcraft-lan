
namespace Engine.Platform;

sealed class AndroidWebBrowser : IWebBrowserLauncher {
    internal static void Register() => WebBrowserManager.SetLauncher(new AndroidWebBrowser());

    public void Open(Uri address) => EngineActivity.Current?.OpenLink(address.AbsoluteUri);
}
