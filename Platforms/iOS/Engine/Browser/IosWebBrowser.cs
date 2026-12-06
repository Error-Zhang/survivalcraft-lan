using Foundation;
using UIKit;

namespace Engine;

public static partial class WebBrowserManager {
    static partial void OpenPlatformUrl(Uri address) {
        using NSUrl url = new(address.AbsoluteUri);
        using UIApplicationOpenUrlOptions options = new();
        UIApplication.SharedApplication.OpenUrl(url, options, null);
    }
}
