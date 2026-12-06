using Engine.Platform;

namespace Engine;

public static class WebBrowserManager {
    static volatile IWebBrowserLauncher s_launcher;

    public static void SetLauncher(IWebBrowserLauncher launcher) {
        ArgumentNullException.ThrowIfNull(launcher);
        s_launcher = launcher;
    }

    public static void LaunchBrowser(string url) {
        IWebBrowserLauncher launcher = s_launcher;
        if (launcher is null || string.IsNullOrWhiteSpace(url)) {
            return;
        }
        url = url.Trim();
        try {
            if ((url.StartsWith("./", StringComparison.Ordinal) || url.StartsWith("../", StringComparison.Ordinal))
                && launcher.TryOpenRelative(url)) {
                return;
            }
            if (!url.Contains("://", StringComparison.Ordinal)) {
                url = $"https://{url}";
            }
            if (Uri.TryCreate(url, UriKind.Absolute, out Uri address) && address.Scheme is "http" or "https") {
                launcher.Open(address);
            }
        }
        catch (Exception error) {
            Log.Error($"Error opening browser: {error.Message}");
        }
    }
}
