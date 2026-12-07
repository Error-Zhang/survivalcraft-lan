using System.Text;
using Game;
using Game.IContentReader;

namespace Survivalcraft.UnitTests;

sealed class ContentTestAssets : IDisposable {
    readonly Dictionary<string, ContentInfo> m_previous = [];
    readonly List<ContentInfo> m_created = [];
    readonly Dictionary<string, IContentReader> m_readers = [];

    public void AddReader(IContentReader reader) {
        m_readers.TryAdd(reader.Type, ContentManager.ReaderList.GetValueOrDefault(reader.Type));
        ContentManager.ReaderList[reader.Type] = reader;
    }

    public void Add(string path, string content) {
        m_previous.TryAdd(path, ContentManager.Resources.GetValueOrDefault(path));
        ContentInfo asset = new(path);
        asset.SetContentStream(new MemoryStream(Encoding.UTF8.GetBytes(content), writable: false));
        m_created.Add(asset);
        ContentManager.Add(asset);
    }

    public void Dispose() {
        foreach ((string path, ContentInfo previous) in m_previous) {
            ContentManager.Resources.TryRemove(path, out _);
            ContentManager.InvalidateResourceCache(path);
            if (previous != null) {
                ContentManager.Add(previous);
            }
        }
        foreach (ContentInfo content in m_created) {
            content.Dispose();
        }
        foreach ((string type, IContentReader previous) in m_readers) {
            if (previous == null) {
                ContentManager.ReaderList.Remove(type);
            }
            else {
                ContentManager.ReaderList[type] = previous;
            }
        }
    }
}
