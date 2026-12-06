namespace Engine.Platform;

public interface IFileAssociationBackend {
    void Register(string applicationId, string displayName, IReadOnlyList<FileAssociationType> fileTypes);
    void Unregister(string applicationId, IReadOnlyList<string> extensions);
    bool IsRegistered(string applicationId, string displayName, IReadOnlyList<string> extensions);
}
