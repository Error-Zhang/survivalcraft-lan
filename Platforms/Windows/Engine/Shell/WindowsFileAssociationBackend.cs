
namespace Engine.Platform;

sealed class WindowsFileAssociationBackend : IFileAssociationBackend {
    internal static void Initialize() => FileAssociations.SetBackend(new WindowsFileAssociationBackend());

    public void Register(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes) =>
        WindowsFileAssociations.Register(applicationId, displayName, fileTypes);

    public void Unregister(string applicationId, IReadOnlyList<string> extensions) =>
        WindowsFileAssociations.Unregister(applicationId, extensions);

    public bool IsRegistered(string applicationId, string displayName, IReadOnlyList<string> extensions) =>
        WindowsFileAssociations.IsRegistered(applicationId, displayName, extensions);
}
