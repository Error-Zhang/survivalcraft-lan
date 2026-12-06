using System.Diagnostics;

namespace Engine;

public static partial class WebBrowserManager {
    static partial void OpenPlatformUrl(Uri address) {
        using Process process = Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
    }
}
