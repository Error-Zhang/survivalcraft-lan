namespace Engine;

public static partial class WebBrowserManager {
    static partial void OpenPlatformUrl(Uri address) => Window.Activity?.OpenLink(address.AbsoluteUri);
}
