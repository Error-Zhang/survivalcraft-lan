namespace Engine;

public static partial class WebBrowserManager {
    public static void LaunchBrowser(string url) {
        if (string.IsNullOrWhiteSpace(url)) {
            return;
        }
        url = url.Trim();
        try {
            bool relativeOpened = false;
            OpenRelativeUrl(url, ref relativeOpened);
            if (relativeOpened) {
                return;
            }
            if (!url.Contains("://", StringComparison.Ordinal)) {
                url = $"https://{url}";
            }
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri address) && address.Scheme is "http" or "https") {
                OpenPlatformUrl(address);
            }
        }
        catch (Exception error) {
            Log.Error($"Error opening browser: {error.Message}");
        }
    }

    static partial void OpenRelativeUrl(string url, ref bool opened);
    static partial void OpenPlatformUrl(Uri address);
}
