using System.Diagnostics;

namespace Engine {
    public class DebugLogSink : ILogSink {
        public LogType MinimumLogType { get; set; }

        public void Log(LogType logType, string message) {
            if (logType >= MinimumLogType && Debugger.IsLogging()) {
                Debugger.Log((int)logType, "Engine", $"{message}{Environment.NewLine}");
            }
        }

        public void Dispose() { }
    }
}
