namespace Engine.Platform;

public static partial class FileAssociations {
    static partial void SetSupport(ref bool supported) => supported = true;

    static partial void RegisterCore(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes) =>
        WindowsFileAssociations.Register(applicationId, displayName, fileTypes);

    static partial void UnregisterCore(string applicationId, IReadOnlyList<string> extensions) =>
        WindowsFileAssociations.Unregister(applicationId, extensions);

    static partial void CheckRegistration(string applicationId, string displayName, IReadOnlyList<string> extensions, ref bool registered) =>
        registered = WindowsFileAssociations.IsRegistered(applicationId, displayName, extensions);
}
