using Engine;

namespace Game;

public static class BuiltInContent {
    const string ArchivePath = "app:/Content.zip";
    static volatile Func<Stream> m_openArchive;

    // 宿主在启动时提供可读取且可定位的流，由内置内容归档负责释放。
    public static void SetArchiveSource(Func<Stream> openArchive) {
        ArgumentNullException.ThrowIfNull(openArchive);
        m_openArchive = openArchive;
    }

    internal static Stream OpenArchive() => m_openArchive is { } openArchive ? openArchive() : OpenAppArchive();

    public static Stream OpenAppArchive(Func<Stream> openFallback = null) {
        using Stream source = Storage.FileExists(ArchivePath)
            ? Storage.OpenFile(ArchivePath, OpenFileMode.Read)
            : openFallback?.Invoke() ?? throw new FileNotFoundException("Unable to load Content.zip.");
        MemoryStream buffer = new();
        source.CopyTo(buffer);
        buffer.Position = 0;
        return buffer;
    }
}
