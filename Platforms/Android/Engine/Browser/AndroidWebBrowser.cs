using System.Runtime.CompilerServices;

namespace Engine.Platform;

sealed class AndroidWebBrowser : IWebBrowserLauncher {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => WebBrowserManager.SetLauncher(new AndroidWebBrowser());
#pragma warning restore CA2255

    public void Open(Uri address) => EngineActivity.Current?.OpenLink(address.AbsoluteUri);
}
