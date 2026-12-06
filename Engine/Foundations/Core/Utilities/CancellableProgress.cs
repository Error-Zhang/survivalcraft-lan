namespace Engine;

public sealed class CancellableProgress : IDisposable {
    private readonly Lock m_lifetimeLock = new();
    private readonly CancellationTokenSource m_source = new();
    private bool m_cancelling;
    private bool m_disposed;

    public volatile float Completed;
    public volatile float Total;

    public CancellationToken CancellationToken { get; }

    public CancellableProgress() => CancellationToken = m_source.Token;

    public void Cancel() {
        lock (m_lifetimeLock) {
            if (m_disposed || m_cancelling || CancellationToken.IsCancellationRequested) {
                return;
            }
            m_cancelling = true;
        }

        try {
            m_source.Cancel();
        }
        finally {
            lock (m_lifetimeLock) {
                m_cancelling = false;
                if (m_disposed) {
                    m_source.Dispose();
                }
            }
        }
    }

    public void Dispose() {
        lock (m_lifetimeLock) {
            if (m_disposed) {
                return;
            }
            m_disposed = true;
            // 取消回调可能结束操作并释放进度，等回调全部返回后再释放令牌源。
            if (!m_cancelling) {
                m_source.Dispose();
            }
        }
    }
}
