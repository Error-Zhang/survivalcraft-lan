namespace Engine.Serialization;

internal sealed class BinaryArchiveStream<T>(Func<Stream, T> createReaderOrWriter) : IDisposable where T : class, IDisposable {
    T m_readerOrWriter;
    Stream m_stream;
    bool m_leaveOpen;

    public T ReaderOrWriter => m_readerOrWriter ?? throw new ObjectDisposedException(typeof(T).Name);

    public void Reset(Stream stream, bool leaveOpen) {
        T next = createReaderOrWriter(stream);
        // 底层读写器始终保留流，由归档统一管理流的所有权。
        try {
            Release(!ReferenceEquals(stream, m_stream));
        }
        catch {
            try {
                next.Dispose();
            }
            catch {
                // 保留释放旧读写器时的原始异常。
            }
            throw;
        }
        m_readerOrWriter = next;
        m_stream = stream;
        m_leaveOpen = leaveOpen;
    }

    public void Dispose() => Release(closeOwnedStream: true);

    void Release(bool closeOwnedStream) {
        T previous = m_readerOrWriter;
        Stream stream = m_stream;
        m_readerOrWriter = null;
        m_stream = null;
        try {
            previous?.Dispose();
        }
        finally {
            if (closeOwnedStream && !m_leaveOpen) {
                stream?.Dispose();
            }
        }
    }
}
