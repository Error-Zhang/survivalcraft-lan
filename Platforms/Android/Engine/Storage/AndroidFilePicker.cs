namespace Engine.Platform;

sealed class AndroidFilePicker {
    static readonly Task<(Stream Stream, string FileName)> s_noSelection = Task.FromResult<(Stream, string)>((null, null));
    readonly Lock m_gate = new();
    TaskCompletionSource<(Stream Stream, string FileName)> m_pending;
    bool m_readingResult;
    bool m_closed;

    public Task<(Stream Stream, string FileName)> Choose(Action<Action> dispatch, Action launch) {
        TaskCompletionSource<(Stream Stream, string FileName)> request;
        lock (m_gate) {
            if (m_closed) {
                return s_noSelection;
            }
            if (m_pending != null) {
                return Task.FromException<(Stream, string)>(new InvalidOperationException("文件选择器已有未完成的请求。"));
            }
            m_pending = request = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        try {
            dispatch(() => Launch(request, launch));
        }
        catch (Exception error) {
            Fail(request, error);
        }
        return request.Task;
    }

    void Launch(TaskCompletionSource<(Stream, string)> request, Action launch) {
        try {
            lock (m_gate) {
                if (ReferenceEquals(request, m_pending)) {
                    launch();
                }
            }
        }
        catch (Exception error) {
            Fail(request, error);
        }
    }

    public void Complete(Func<(Stream Stream, string FileName)> readResult) {
        TaskCompletionSource<(Stream Stream, string FileName)> request;
        lock (m_gate) {
            if (m_pending == null || m_readingResult) {
                return;
            }
            request = m_pending;
            m_readingResult = true;
        }

        (Stream Stream, string FileName) result;
        try {
            result = readResult();
        }
        catch (Exception error) {
            Fail(request, error);
            return;
        }

        if (TakeRequest(request)) {
            request.SetResult(result);
        }
        else {
            // 销毁若先结束了请求，文件流仍归选择器负责。
            result.Stream?.Dispose();
        }
    }

    public void Close() {
        TaskCompletionSource<(Stream, string)> request;
        lock (m_gate) {
            m_closed = true;
            request = m_pending;
            m_pending = null;
        }
        request?.SetResult((null, null));
    }

    void Fail(TaskCompletionSource<(Stream, string)> request, Exception error) {
        if (TakeRequest(request)) {
            request.SetException(error);
        }
    }

    bool TakeRequest(TaskCompletionSource<(Stream, string)> request) {
        lock (m_gate) {
            if (!ReferenceEquals(request, m_pending)) {
                return false;
            }
            m_pending = null;
            m_readingResult = false;
            return true;
        }
    }
}
