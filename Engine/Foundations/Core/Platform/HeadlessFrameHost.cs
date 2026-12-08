namespace Engine.Platform;

public sealed class HeadlessFrameHost : IDisposable {
    readonly int m_threadId = Environment.CurrentManagedThreadId;
    bool m_runningFrame;
    bool m_stopping;
    bool m_disposed;

    public HeadlessFrameHost() {
        Dispatcher.Initialize(requireNewSession: true);
    }

    public void RunFrame(Action update) {
        VerifyThread();
        ObjectDisposedException.ThrowIf(m_disposed, this);
        ArgumentNullException.ThrowIfNull(update);
        if (m_stopping || m_runningFrame) {
            throw new InvalidOperationException("当前宿主状态无法开始新帧。");
        }
        m_runningFrame = true;
        try {
            Time.BeforeFrame();
            try {
                Dispatcher.ExecuteActionsOnCurrentThread();
                update();
            }
            finally {
                Time.AfterFrame(applyFrameDurationLimit: false);
            }
        }
        finally {
            m_runningFrame = false;
        }
    }

    public void BeginShutdown() {
        VerifyThread();
        if (!m_disposed && !m_stopping) {
            m_stopping = true;
            // 关闭世界前先解除等待主线程的后台任务，主线程仍可执行同步清理。
            Dispatcher.BeginShutdown();
        }
    }

    public void Dispose() {
        VerifyThread();
        if (!m_disposed) {
            m_disposed = true;
            Dispatcher.Shutdown();
        }
    }

    void VerifyThread() {
        if (Environment.CurrentManagedThreadId != m_threadId) {
            throw new InvalidOperationException("无窗口宿主必须由拥有它的线程推进和关闭。");
        }
    }
}
