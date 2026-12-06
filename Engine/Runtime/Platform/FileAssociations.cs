namespace Engine.Platform;

public readonly record struct FileAssociationType(string Extension, string Description, string LocalizedDescription);

public static partial class FileAssociations {
    public static bool IsSupported { get; } = DetectSupport();

    public static void Register(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes) {
        RequireSupport();
        RegisterCore(applicationId, displayName, fileTypes);
    }

    public static void Unregister(string applicationId, IReadOnlyList<string> extensions) {
        RequireSupport();
        UnregisterCore(applicationId, extensions);
    }

    public static bool IsRegistered(string applicationId, string displayName, IReadOnlyList<string> extensions) {
        bool registered = false;
        CheckRegistration(applicationId, displayName, extensions, ref registered);
        return registered;
    }

    static bool DetectSupport() {
        bool supported = false;
        SetSupport(ref supported);
        return supported;
    }

    static void RequireSupport() {
        if (!IsSupported) {
            throw new PlatformNotSupportedException("This host does not support file associations.");
        }
    }

    static partial void SetSupport(ref bool supported);

    static partial void RegisterCore(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes);

    static partial void UnregisterCore(string applicationId, IReadOnlyList<string> extensions);

    static partial void CheckRegistration(string applicationId, string displayName, IReadOnlyList<string> extensions, ref bool registered);
}
