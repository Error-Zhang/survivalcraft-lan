namespace Engine {
    public class StreamLogSink : ILogSink, IDisposable {
        readonly object m_lock = new();
        readonly StreamWriter m_writer;
        bool m_disposed;

        public LogType MinimumLogType { get; set; }

        public StreamLogSink(Stream stream, bool leaveOpen = false) {
            ArgumentNullException.ThrowIfNull(stream);
            if (stream.CanSeek) {
                stream.Seek(0, SeekOrigin.End);
            }
            m_writer = new StreamWriter(stream, leaveOpen: leaveOpen);
        }

        public void Log(LogType logType, string message) {
            lock (m_lock) {
                if (m_disposed || logType < MinimumLogType) {
                    return;
                }
                string str = logType switch {
                    LogType.Debug => "DEBUG: ",
                    LogType.Verbose => "INFO: ",
                    LogType.Information => "INFO: ",
                    LogType.Warning => "WARNING: ",
                    LogType.Error => "ERROR: ",
                    _ => string.Empty
                };
                m_writer.Write(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                m_writer.Write(" ");
                m_writer.Write(str);
                m_writer.WriteLine(message);
                m_writer.Flush();
            }
        }

        public void Dispose() {
            lock (m_lock) {
                if (!m_disposed) {
                    m_disposed = true;
                    m_writer.Dispose();
                }
            }
        }
    }
}
