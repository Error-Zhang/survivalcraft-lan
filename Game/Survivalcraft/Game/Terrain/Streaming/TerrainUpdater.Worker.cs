using Engine;

namespace Game;

public partial class TerrainUpdater {
    readonly Lock m_workerLifecycle = new();
    readonly Lock m_unpauseLock = new();
    readonly ManualResetEvent m_workerStop = new(false);
    readonly ManualResetEvent m_pauseEvent = new(true);
    readonly WaitHandle[] m_workerWake;
    readonly WaitHandle[] m_workerTurn;
    volatile Task m_updateWorker;
    bool m_unpauseUpdateThread;
    volatile bool m_workerStopped;
    bool m_disposed;

    internal void StartUpdateThread() {
        lock (m_workerLifecycle) {
            if (m_workerStopped || m_updateWorker != null) {
                return;
            }
            m_workerStop.Reset();
            UnpauseUpdateThread();
            m_updateWorker = Task.Run(ThreadUpdateFunction);
        }
    }

    internal void StopUpdateThread() {
        EnsureCanJoinWorker();
        lock (m_workerLifecycle) {
            JoinUpdateThread();
        }
    }

    internal void StopWorker() {
        EnsureCanJoinWorker();
        lock (m_workerLifecycle) {
            EnsureCanJoinWorker();
            m_workerStopped = true;
            JoinUpdateThread();
        }
    }

    public virtual void Dispose() {
        EnsureCanJoinWorker();
        lock (m_workerLifecycle) {
            if (m_disposed) {
                return;
            }
            EnsureCanJoinWorker();
            m_workerStopped = true;
            m_disposed = true;
            SettingsManager.SettingChanged -= SettingsManager_SettingChanged;
            try {
                JoinUpdateThread();
            }
            finally {
                lock (m_unpauseLock) {
                    m_pauseEvent.Dispose();
                }
                m_workerStop.Dispose();
                m_updateEvent.Dispose();
            }
        }
    }

    void EnsureCanJoinWorker() {
        if (m_updateWorker is Task worker && worker.Id == Task.CurrentId) {
            throw new InvalidOperationException("地形更新线程不能等待自身退出。");
        }
    }

    void JoinUpdateThread() {
        Task worker = m_updateWorker;
        if (worker == null) {
            return;
        }
        EnsureCanJoinWorker();
        // 更新令牌必须由持有方归还。退出信号单独唤醒等待中的工作线程。
        m_workerStop.Set();
        try {
            worker.GetAwaiter().GetResult();
        }
        finally {
            m_updateWorker = null;
        }
    }

    public virtual void ThreadUpdateFunction() {
        while (WaitHandle.WaitAny(m_workerWake) == 1 && WaitHandle.WaitAny(m_workerTurn) == 1) {
            try {
                if (m_workerStop.WaitOne(0)) {
                    return;
                }
                if (m_pauseEvent.WaitOne(0) && SynchronousUpdateFunction()) {
                    lock (m_unpauseLock) {
                        if (!m_unpauseUpdateThread) {
                            m_pauseEvent.Reset();
                        }
                        m_unpauseUpdateThread = false;
                    }
                }
            }
            catch (Exception error) {
                Log.Error(error.ToString());
            }
            finally {
                m_updateEvent.Set();
            }
        }
    }

    public virtual void UnpauseUpdateThread() {
        lock (m_unpauseLock) {
            if (!m_workerStopped) {
                m_unpauseUpdateThread = true;
                m_pauseEvent.Set();
            }
        }
    }
}
