using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32;

[assembly: InternalsVisibleTo("Survivalcraft.UnitTests")]

namespace Engine.Platform;

internal static partial class WindowsFileAssociations {
    const string ClassesPath = @"Software\Classes";
    const string ExplorerFileExtensionsPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts";
    const string OpenCommandPath = @"shell\open\command";
    const uint AssociationChanged = 0x08000000;

    public static void Register(string progIdPrefix, string friendlyAppName, IReadOnlyList<FileAssociationType> fileTypes) {
        using RegistryKey currentUser = OpenCurrentUser();
        Register(new CurrentUserRegistry(currentUser), GetApplicationLaunch(), progIdPrefix, friendlyAppName, fileTypes);
        NotifyShell();
    }

    public static void Unregister(string progIdPrefix, IReadOnlyList<string> extensions) {
        using RegistryKey currentUser = OpenCurrentUser();
        Unregister(new CurrentUserRegistry(currentUser), progIdPrefix, extensions);
        NotifyShell();
    }

    public static bool IsRegistered(string progIdPrefix, string friendlyAppName, IReadOnlyList<string> extensions) {
        using RegistryKey currentUser = OpenCurrentUser();
        return IsRegistered(new CurrentUserRegistry(currentUser), GetApplicationLaunch(), progIdPrefix, friendlyAppName, extensions);
    }

    internal static void Register(IRegistry registry, ApplicationLaunch application, string progIdPrefix, string friendlyAppName,
        IReadOnlyList<FileAssociationType> fileTypes) {
        ValidateKeyName(progIdPrefix);
        foreach (FileAssociationType fileType in fileTypes) {
            ValidateExtension(fileType.Extension);
        }

        foreach (FileAssociationType fileType in fileTypes) {
            string progId = progIdPrefix + fileType.Extension;
            string progIdPath = GetProgIdPath(progId);
            using IRegistryKey progIdKey = registry.Create(progIdPath);
            progIdKey.SetString(string.Empty, fileType.Description);
            progIdKey.SetString("FriendlyAppName", friendlyAppName);
            progIdKey.SetString("FriendlyTypeName", fileType.LocalizedDescription);

            using IRegistryKey iconKey = registry.Create($@"{progIdPath}\DefaultIcon");
            iconKey.SetString(string.Empty, $"\"{application.IconPath}\",0");

            using IRegistryKey commandKey = registry.Create($@"{progIdPath}\{OpenCommandPath}");
            commandKey.SetString(string.Empty, application.Command);

            using IRegistryKey openWithKey = registry.Create(GetOpenWithPath(fileType.Extension));
            openWithKey.SetEmptyValue(progId);
        }
    }

    internal static bool IsRegistered(IRegistry registry, ApplicationLaunch application, string progIdPrefix, string friendlyAppName,
        IReadOnlyList<string> extensions) {
        ValidateKeyName(progIdPrefix);
        foreach (string extension in extensions) {
            ValidateExtension(extension);
            string progId = progIdPrefix + extension;
            string progIdPath = GetProgIdPath(progId);

            using IRegistryKey progIdKey = registry.Open(progIdPath);
            if (progIdKey?.GetString("FriendlyAppName") != friendlyAppName) {
                return false;
            }

            using IRegistryKey commandKey = registry.Open($@"{progIdPath}\{OpenCommandPath}");
            if (commandKey?.GetString(string.Empty) != application.Command) {
                return false;
            }

            using IRegistryKey openWithKey = registry.Open(GetOpenWithPath(extension));
            if (openWithKey?.HasValue(progId) != true) {
                return false;
            }
        }
        return true;
    }

    internal static void Unregister(IRegistry registry, string progIdPrefix, IReadOnlyList<string> extensions) {
        ValidateKeyName(progIdPrefix);
        foreach (string extension in extensions) {
            ValidateExtension(extension);
        }

        foreach (string extension in extensions) {
            string progId = progIdPrefix + extension;
            using (IRegistryKey openWithKey = registry.Open(GetOpenWithPath(extension), writable: true)) {
                openWithKey?.DeleteValue(progId);
            }
            registry.DeleteTree(GetProgIdPath(progId));
        }
    }

    static ApplicationLaunch GetApplicationLaunch() {
        string processPath = Environment.ProcessPath
            ?? throw new InvalidOperationException("Could not determine the application path.");
        string entryAssemblyPath = IsDotNetHost(processPath) ? Assembly.GetEntryAssembly()?.Location : null;
        return ResolveApplicationLaunch(processPath, entryAssemblyPath);
    }

    internal static ApplicationLaunch ResolveApplicationLaunch(string processPath, string entryAssemblyPath) {
        if (!IsDotNetHost(processPath)) {
            return new ApplicationLaunch($"\"{processPath}\" \"%1\"", processPath);
        }
        if (string.IsNullOrEmpty(entryAssemblyPath)) {
            throw new InvalidOperationException("Could not determine the application assembly path.");
        }

        // 批处理通过 dotnet 启动 DLL。同目录的游戏启动程序可在资源管理器中直接启动。
        string appHostPath = Path.ChangeExtension(entryAssemblyPath, ".exe");
        if (File.Exists(appHostPath)) {
            return new ApplicationLaunch($"\"{appHostPath}\" \"%1\"", appHostPath);
        }
        return new ApplicationLaunch($"\"{processPath}\" \"{entryAssemblyPath}\" \"%1\"", entryAssemblyPath);
    }

    static bool IsDotNetHost(string processPath) =>
        string.Equals(Path.GetFileName(processPath), "dotnet.exe", StringComparison.OrdinalIgnoreCase);

    internal readonly record struct ApplicationLaunch(string Command, string IconPath);

    static RegistryKey OpenCurrentUser() => RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Default);

    static string GetProgIdPath(string progId) => $@"{ClassesPath}\{progId}";

    static string GetOpenWithPath(string extension) => $@"{ExplorerFileExtensionsPath}\{extension}\OpenWithProgids";

    static void ValidateExtension(string extension) {
        ValidateKeyName(extension);
        if (extension.Length <= 1 || extension[0] != '.') {
            throw new ArgumentException("Expected a file extension starting with a dot.", nameof(extension));
        }
    }

    static void ValidateKeyName(string name) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Contains('\\') || name.Contains('/') || name.Contains('\0')) {
            throw new ArgumentException("Expected a single registry key name.", nameof(name));
        }
    }

    static void NotifyShell() => SHChangeNotify(AssociationChanged, 0, IntPtr.Zero, IntPtr.Zero);

    [LibraryImport("shell32.dll")]
    private static partial void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);

    internal interface IRegistry {
        IRegistryKey Create(string path);
        IRegistryKey Open(string path, bool writable = false);
        void DeleteTree(string path);
    }

    internal interface IRegistryKey : IDisposable {
        void SetString(string name, string value);
        void SetEmptyValue(string name);
        string GetString(string name);
        bool HasValue(string name);
        void DeleteValue(string name);
    }

    sealed class CurrentUserRegistry(RegistryKey root) : IRegistry {
        public IRegistryKey Create(string path) =>
            new RegistryKeyHandle(root.CreateSubKey(path) ?? throw new IOException($"Could not create registry key {path}."));

        public IRegistryKey Open(string path, bool writable = false) {
            RegistryKey key = root.OpenSubKey(path, writable);
            return key != null ? new RegistryKeyHandle(key) : null;
        }

        public void DeleteTree(string path) => root.DeleteSubKeyTree(path, throwOnMissingSubKey: false);
    }

    sealed class RegistryKeyHandle(RegistryKey key) : IRegistryKey {
        public void SetString(string name, string value) => key.SetValue(name, value, RegistryValueKind.String);

        public void SetEmptyValue(string name) => key.SetValue(name, Array.Empty<byte>(), RegistryValueKind.None);

        public string GetString(string name) => key.GetValue(name) as string;

        public bool HasValue(string name) => key.GetValueNames().Contains(name, StringComparer.OrdinalIgnoreCase);

        public void DeleteValue(string name) => key.DeleteValue(name, throwOnMissingValue: false);

        public void Dispose() => key.Dispose();
    }
}
