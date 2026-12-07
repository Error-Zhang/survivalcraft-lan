namespace Engine.Platform;

public enum PlatformKind {
    Windows,
    Android,
    Linux,
    Other,
    Browser,
    IOS
}

public static class PlatformInfo {
    public static PlatformKind Current {
        get {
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
            return PlatformKind.Other;
        }
    }
}
