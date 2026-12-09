using Foundation;
using UIKit;

namespace Engine.Platform;

sealed class IosWebBrowser : IWebBrowserLauncher {
    internal static void Register() => WebBrowserManager.SetLauncher(new IosWebBrowser());

    public void Open(Uri address) {
        using NSUrl url = new(address.AbsoluteUri);
        using UIApplicationOpenUrlOptions options = new();
        UIApplication.SharedApplication.OpenUrl(url, options, null);
    }
}
