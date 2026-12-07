namespace Game;

public class ContentInfo : IDisposable {
    readonly Lock m_contentLock = new();
    ArraySegment<byte> m_content;
    bool m_disposed;

    public readonly string AbsolutePath;
    public readonly string ContentPath;
    public readonly string ContentSuffix;
    public readonly string Filename;

    public ContentInfo(string absolutePath) {
        AbsolutePath = absolutePath;
        int extensionStart = absolutePath.LastIndexOf('.');
        ContentPath = extensionStart >= 0 ? absolutePath[..extensionStart] : absolutePath;
        ContentSuffix = extensionStart >= 0 ? absolutePath[extensionStart..] : null;
        Filename = Path.GetFileName(absolutePath);
    }

    // 交接后关闭流。移交缓冲区所有权时，调用方也交出对底层数组的访问。
    public void SetContentStream(Stream stream, bool takeBufferOwnership = false) {
        ArgumentNullException.ThrowIfNull(stream);
        if (stream is not MemoryStream memoryStream) {
            throw new ArgumentException("资源内容需要内存流。", nameof(stream));
        }

        lock (m_contentLock) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            ArraySegment<byte> content;
            using (memoryStream) {
                // 某些派生流到第一次访问时才物化内容。
                if (!memoryStream.CanRead) {
                    throw new ObjectDisposedException(memoryStream.GetType().Name);
                }
                content = takeBufferOwnership && memoryStream.TryGetBuffer(out ArraySegment<byte> buffer)
                    ? buffer
                    : new ArraySegment<byte>(memoryStream.ToArray());
            }
            ObjectDisposedException.ThrowIf(m_disposed, this);
            m_content = content;
        }
    }

    public Stream OpenRead() {
        ArraySegment<byte> content = GetSnapshot();
        return new MemoryStream(content.Array, content.Offset, content.Count, writable: false, publiclyVisible: false);
    }

    public byte[] CopyBytes() => GetSnapshot().AsSpan().ToArray();

    ArraySegment<byte> GetSnapshot() {
        lock (m_contentLock) {
            ObjectDisposedException.ThrowIf(m_disposed, this);
            return m_content.Array != null ? m_content : throw new InvalidOperationException($"资源 {AbsolutePath} 尚未提供内容。");
        }
    }

    public void Dispose() {
        lock (m_contentLock) {
            m_content = default;
            m_disposed = true;
        }
    }
}