using System.Runtime.CompilerServices;

namespace Engine {
    public static class Log {
        static readonly object m_registryLock = new();
        static readonly object m_dispatchLock = new();
        static readonly ConditionalWeakTable<ILogSink, SinkState> m_sinkStates = new();
        static Registration[] m_registrations = [];
        static volatile LogType m_minimumLogType = LogType.Verbose;
        [ThreadStatic]
        static bool m_dispatching;

        public static LogType MinimumLogType {
            get => m_minimumLogType;
            set => m_minimumLogType = value;
        }

        internal static Action<string> StringErrorHandler { get; set; }

        public static void Write(LogType type, string message) {
            if (type < MinimumLogType || m_dispatching) {
                return;
            }
            List<SinkState> disposeAfterDispatch = null;
            lock (m_dispatchLock) {
                Registration[] registrations = Volatile.Read(ref m_registrations);
                m_dispatching = true;
                try {
                    foreach (Registration registration in registrations) {
                        if (registration.State.Write(registration, type, message)) {
                            (disposeAfterDispatch ??= []).Add(registration.State);
                        }
                    }
                }
                finally {
                    m_dispatching = false;
                }
            }
            if (disposeAfterDispatch != null) {
                DisposeSinks(disposeAfterDispatch);
            }
        }

        public static void Debug(object message) {
            Write(LogType.Debug, message != null ? message.ToString() : "null");
        }

        public static void Debug(string message) {
            Write(LogType.Debug, message);
        }

        public static void Debug(string format, params object[] parameters) {
            Write(LogType.Debug, string.Format(format, parameters));
        }

        public static void Verbose(object message) {
            Write(LogType.Verbose, message != null ? message.ToString() : "null");
        }

        public static void Verbose(string message) {
            Write(LogType.Verbose, message);
        }

        public static void Verbose(string format, params object[] parameters) {
            Write(LogType.Verbose, string.Format(format, parameters));
        }

        public static void Information(object message) {
            Write(LogType.Information, message != null ? message.ToString() : "null");
        }

        public static void Information(string message) {
            Write(LogType.Information, message);
        }

        public static void Information(string format, params object[] parameters) {
            Write(LogType.Information, string.Format(format, parameters));
        }

        public static void Warning(object message) {
            Write(LogType.Warning, message != null ? message.ToString() : "null");
        }

        public static void Warning(string message) {
            Write(LogType.Warning, message);
        }

        public static void Warning(string format, params object[] parameters) {
            Write(LogType.Warning, string.Format(format, parameters));
        }

        public static void Error(object message) {
            Write(LogType.Error, message != null ? message.ToString() : "null");
        }

        public static void Error(string message) {
            if (m_dispatching) {
                return;
            }
            Write(LogType.Error, message);
            m_dispatching = true;
            try {
                StringErrorHandler?.Invoke(message);
            }
            catch (Exception exception) {
                ReportFailure(exception);
            }
            finally {
                m_dispatching = false;
            }
        }

        public static void Error(string format, params object[] parameters) {
            Write(LogType.Error, string.Format(format, parameters));
        }

        public static void Warning(Exception e) {
            Write(LogType.Warning, e?.ToString() ?? "null");
        }

        public static void Error(Exception e) {
            Write(LogType.Error, e?.ToString() ?? "null");
        }

        public static void AddLogSink(ILogSink logSink) {
            ArgumentNullException.ThrowIfNull(logSink);
            lock (m_registryLock) {
                SinkState state = m_sinkStates.GetValue(logSink, static sink => new SinkState(sink));
                if (state.Registration != null) {
                    return;
                }
                ObjectDisposedException.ThrowIf(state.IsClosing, logSink);
                Registration registration = new(state);
                state.Registration = registration;
                Volatile.Write(ref m_registrations, [.. m_registrations, registration]);
            }
        }

        // 解绑后已开始的写入可以结束，接收器的所有权交还给调用方。
        public static void RemoveLogSink(ILogSink logSink) {
            ArgumentNullException.ThrowIfNull(logSink);
            lock (m_registryLock) {
                if (!m_sinkStates.TryGetValue(logSink, out SinkState state) || state.Registration is not { } registration) {
                    return;
                }
                state.Registration = null;
                Volatile.Write(ref m_registrations, Array.FindAll(m_registrations, item => item != registration));
            }
        }

        public static void RemoveAllLogSinks() {
            lock (m_registryLock) {
                foreach (Registration registration in m_registrations) {
                    registration.State.Registration = null;
                }
                Volatile.Write(ref m_registrations, []);
            }
        }

        // 释放仍注册的接收器。若回调正在写入，该回调退出时完成释放。
        public static void Dispose() {
            List<SinkState> disposeNow = [];
            lock (m_registryLock) {
                foreach (Registration registration in m_registrations) {
                    SinkState state = registration.State;
                    state.Registration = null;
                    if (state.RequestDisposal()) {
                        disposeNow.Add(state);
                    }
                }
                Volatile.Write(ref m_registrations, []);
            }
            DisposeSinks(disposeNow);
        }

        static void DisposeSinks(List<SinkState> sinks) {
            List<Exception> errors = null;
            foreach (SinkState state in sinks) {
                try {
                    state.DisposeSink();
                }
                catch (Exception exception) {
                    (errors ??= []).Add(exception);
                }
            }
            if (errors != null) {
                ReportFailure(new AggregateException("Failed to dispose log sinks", errors));
            }
        }

        static void ReportFailure(Exception exception) {
            try {
                Console.Error.WriteLine(exception);
            }
            catch {
                // 日志关闭后，备用输出也可能已经不可用。
            }
        }

        sealed class Registration(SinkState state) {
            public SinkState State { get; } = state;
        }

        sealed class SinkState(ILogSink sink) {
            const int Writing = 1;
            const int Closing = 2;

            readonly IDisposable m_disposable = sink as IDisposable;
            int m_status;

            public volatile Registration Registration;

            public bool IsClosing => (Volatile.Read(ref m_status) & Closing) != 0;

            public bool RequestDisposal() => m_disposable != null && (Interlocked.Or(ref m_status, Closing) & Writing) == 0;

            public bool Write(Registration registration, LogType type, string message) {
                if (Registration != registration || (m_disposable != null && Interlocked.CompareExchange(ref m_status, Writing, 0) != 0)) {
                    return false;
                }
                bool disposeAfterWrite;
                try {
                    sink.Log(type, message);
                }
                catch {
                    // 一个日志接收器失败后继续写入其他接收器。
                }
                finally {
                    disposeAfterWrite = m_disposable != null && (Interlocked.And(ref m_status, ~Writing) & Closing) != 0;
                }
                return disposeAfterWrite;
            }

            public void DisposeSink() => m_disposable.Dispose();
        }
    }
}
