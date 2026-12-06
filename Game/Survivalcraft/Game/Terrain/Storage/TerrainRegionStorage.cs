using Engine;
using Engine.Voxels;

namespace Game;

sealed class TerrainRegionStorage : IRegionFileSystem {
    readonly string m_directory;

    public TerrainRegionStorage(string worldDirectory) {
        m_directory = Storage.CombinePaths(worldDirectory, "Regions3D");
        Storage.CreateDirectory(m_directory);
    }

    public Stream OpenExisting(string name) {
        try {
            return Storage.OpenFile(Combine(name), OpenFileMode.ReadWrite);
        }
        catch (FileNotFoundException) {
            return null;
        }
    }

    public Stream Create(string name) => Storage.OpenFile(Combine(name), OpenFileMode.Create);

    public IEnumerable<string> ListFiles() => Storage.ListFileNames(m_directory);

    public bool Exists(string name) => Storage.FileExists(Combine(name));

    public void Delete(string name) => Storage.DeleteFile(Combine(name));

    public void Move(string sourceName, string destinationName) =>
        Storage.MoveFileSafely(Combine(sourceName), Combine(destinationName));

    string Combine(string name) => Storage.CombinePaths(m_directory, name);
}
