using System.Runtime.CompilerServices;
using Foundation;
using UIKit;

namespace Engine.Platform;

sealed class IosWebBrowser : IWebBrowserLauncher {
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => WebBrowserManager.SetLauncher(new IosWebBrowser());
#pragma warning restore CA2255

    public void Open(Uri address) {
        using NSUrl url = new(address.AbsoluteUri);
        using UIApplicationOpenUrlOptions options = new();
        UIApplication.SharedApplication.OpenUrl(url, options, null);
    }
}
