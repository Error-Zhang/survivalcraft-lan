namespace Engine;

public static class Dispatcher {
    static readonly Lock m_sync = new();
    static volatile Session m_session;
    static bool m_hasInitialized;

    public static int MainThreadId {
        get {
            lock (m_sync) {
                return m_session?.ThreadId ?? throw new InvalidOperationException("Dispatcher is not initialized.");
            }
        }
    }

    public static void Initialize() => Initialize(requireNewSession: false);

    internal static void Initialize(bool requireNewSession) {
        int threadId = Environment.CurrentManagedThreadId;
        lock (m_sync) {
            if (m_session == null) {
                m_session = new Session(threadId);
                m_hasInitialized = true;
            }
            else if (requireNewSession || m_session.ThreadId != threadId || m_session.IsStopping) {
                throw new InvalidOperationException("Dispatcher already has an active main thread.");
            }
        }
    }

    public static void Dispatch(Action action, bool waitUntilCompleted = false) =>
        Dispatch(action, waitUntilCompleted, requireDispatcher: true);

    public static bool TryDispatch(Action action) =>
        Dispatch(action, waitUntilCompleted: false, requireDispatcher: false);

    static bool Dispatch(Action action, bool waitUntilCompleted, bool requireDispatcher) {
        ArgumentNullException.ThrowIfNull(action);
        if (m_session?.ThreadId == Environment.CurrentManagedThreadId) {
            action();
            return true;
        }

        TaskCompletionSource completion = null;
        lock (m_sync) {
            Session session = m_session;
            if (session == null || session.IsStopping) {
                if (requireDispatcher && !m_hasInitialized) {
                    throw new InvalidOperationException("Dispatcher is not initialized.");
                }
                if (waitUntilCompleted) {
                    throw new OperationCanceledException("Dispatcher has shut down.");
                }
                return false;
            }
            if (waitUntilCompleted) {
                completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            session.Pending.Enqueue(new WorkItem(action, completion));
        }

        completion?.Task.GetAwaiter().GetResult();
        return true;
    }

    public static void ExecuteActionsOnCurrentThread() {
        Session session;
        int pendingCount;
        lock (m_sync) {
            session = m_session;
            if (session == null || session.IsStopping) {
                return;
            }
            if (session.ThreadId != Environment.CurrentManagedThreadId) {
                throw new InvalidOperationException("Only the main thread can execute dispatched actions.");
            }
            if (session.IsExecuting || session.Pending.Count == 0) {
                return;
            }
            session.IsExecuting = true;
            pendingCount = session.Pending.Count;
        }

        try {
            // 本帧只处理进入帧时已有的任务，工作线程新提交的任务留到下一帧。
            for (int index = 0; index < pendingCount; index++) {
                WorkItem work;
                lock (m_sync) {
                    if (session.IsStopping || !session.Pending.TryDequeue(out work)) {
                        break;
                    }
                }
                try {
                    work.Action();
                }
                catch (Exception error) {
                    if (work.Completion != null) {
                        work.Completion.SetException(error);
                    }
                    else {
                        Log.Error("Dispatched action failed. Reason: {0}", error);
                    }
                    continue;
                }
                work.Completion?.SetResult();
            }
        }
        finally {
            lock (m_sync) {
                session.IsExecuting = false;
            }
        }
    }

    internal static void BeginShutdown() {
        lock (m_sync) {
            CancelPending();
        }
    }

    public static void Shutdown() {
        lock (m_sync) {
            CancelPending();
            m_session = null;
        }
    }

    // 关闭回调还能在主线程上同步工作，排队请求立即解除等待。
    static void CancelPending() {
        if (m_session == null) {
            return;
        }
        m_session.IsStopping = true;
        while (m_session.Pending.TryDequeue(out WorkItem work)) {
            work.Completion?.SetCanceled();
        }
    }

    sealed class Session(int threadId) {
        public int ThreadId { get; } = threadId;
        public Queue<WorkItem> Pending { get; } = new();
        public bool IsExecuting;
        public bool IsStopping;
    }

    readonly record struct WorkItem(Action Action, TaskCompletionSource Completion);
}
