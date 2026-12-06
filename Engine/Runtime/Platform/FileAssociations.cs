namespace Engine.Platform;

public readonly record struct FileAssociationType(string Extension, string Description, string LocalizedDescription);

public static class FileAssociations {
    static volatile IFileAssociationBackend s_backend;

    public static bool IsSupported => s_backend != null;

    public static void SetBackend(IFileAssociationBackend backend) {
        ArgumentNullException.ThrowIfNull(backend);
        s_backend = backend;
    }

    public static void Register(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes) =>
        RequireBackend().Register(applicationId, displayName, fileTypes);

    public static void Unregister(string applicationId, IReadOnlyList<string> extensions) =>
        RequireBackend().Unregister(applicationId, extensions);

    public static bool IsRegistered(string applicationId, string displayName, IReadOnlyList<string> extensions) =>
        s_backend?.IsRegistered(applicationId, displayName, extensions) ?? false;

    static IFileAssociationBackend RequireBackend() =>
        s_backend ?? throw new PlatformNotSupportedException("This host does not support file associations.");
}
