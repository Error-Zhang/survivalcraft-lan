using System.Reflection;
using System.Runtime.InteropServices;
using Engine;

namespace Game {
    public static class VersionsManager {
        public enum Platform {
            Windows = 0, Android = 1, Linux = 2, Other = 3, Browser = 4, IOS = 5
        }

        public static string PlatformString => CurrentPlatform.ToString();

        public static Platform CurrentPlatform {
            get {
                if (OperatingSystem.IsWindows()) return Platform.Windows;
                if (OperatingSystem.IsAndroid()) return Platform.Android;
                if (OperatingSystem.IsLinux()) return Platform.Linux;
                if (OperatingSystem.IsBrowser()) return Platform.Browser;
                if (OperatingSystem.IsIOS()) return Platform.IOS;
                return Platform.Other;
            }
        }

        /// <summary>
        ///     Win32NT:Windows
        ///     Unix:Linux
        /// </summary>
        public static PlatformID PlatformID = Environment.OSVersion.Platform;

        public static string PlatformTag = RuntimeInformation.OSDescription;
        public static BuildConfiguration BuildConfiguration => BuildConfiguration.Release;

        public static string Version { get; set; }

        public static string SerializationVersion { get; set; }

        static VersionsManager() {
            Assembly assembly = typeof(VersionsManager).GetTypeInfo().Assembly;
            AssemblyName assemblyName = new(assembly.FullName!);
            Version = $"{assemblyName.Version!.Major}.{assemblyName.Version.Minor}.{assemblyName.Version.Build}.{assemblyName.Version.Revision}";
            SerializationVersion = $"{assemblyName.Version.Major}.{assemblyName.Version.Minor}";
        }
    }
}
