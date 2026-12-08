namespace Engine.Platform;

public enum PlatformKind {
    Windows,
    Android,
    Linux,
    Other,
    Browser,
    IOS,
    MacOS
}

public static class PlatformInfo {
    public static PlatformKind Current { get; } = Detect();

    public static bool IsBrowser => Current == PlatformKind.Browser;

    public static bool IsMobile => Current is PlatformKind.Android or PlatformKind.IOS;

    public static bool IsWindowsFamily => Current == PlatformKind.Windows;

    static PlatformKind Detect() {
        if (OperatingSystem.IsWindows()) {
            return PlatformKind.Windows;
        }
        if (OperatingSystem.IsAndroid()) {
            return PlatformKind.Android;
        }
        if (OperatingSystem.IsLinux()) {
            return PlatformKind.Linux;
        }
        if (OperatingSystem.IsBrowser()) {
            return PlatformKind.Browser;
        }
        if (OperatingSystem.IsIOS()) {
            return PlatformKind.IOS;
        }
        if (OperatingSystem.IsMacOS()) {
            return PlatformKind.MacOS;
        }
        return PlatformKind.Other;
    }
}
