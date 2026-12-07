using System.Text;

namespace Engine {
    public class ConsoleLogSink : ILogSink {
        public ConsoleLogSink() {
            if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsIOS() && !OperatingSystem.IsBrowser()) {
                Console.OutputEncoding = Encoding.UTF8;
            }
        }

        public LogType MinimumLogType { get; set; }

        public void Log(LogType logType, string message) {
            if (logType >= MinimumLogType) {
                string value;
                TextWriter textWriter;
                switch (logType) {
                    case LogType.Debug:
                        value = "DEBUG: ";
                        textWriter = Console.Out;
                        break;
                    case LogType.Verbose:
                        value = "INFO: ";
                        textWriter = Console.Out;
                        break;
                    case LogType.Information:
                        value = "INFO: ";
                        textWriter = Console.Out;
                        break;
                    case LogType.Warning:
                        value = "WARNING: ";
                        textWriter = Console.Out;
                        break;
                    case LogType.Error:
                        value = "ERROR: ";
                        textWriter = Console.Error;
                        break;
                    default:
                        value = string.Empty;
                        textWriter = Console.Out;
                        break;
                }
                textWriter.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {value}{message}");
            }
        }

        public void Dispose() { }
    }
}
