using Engine.Browser;

namespace Engine;

public static partial class WebBrowserManager {
    static partial void OpenPlatformUrl(Uri address) => BrowserInterop.OpenUrlInNewTab(address.AbsoluteUri);

    static partial void OpenRelativeUrl(string url, ref bool opened) {
        // 允许访问站点内相邻页面，系统地址由绝对 URL 路径处理。
        if (url.StartsWith("./", StringComparison.Ordinal) || url.StartsWith("../", StringComparison.Ordinal)) {
            BrowserInterop.OpenUrlInNewTab(url);
            opened = true;
        }
    }
}
