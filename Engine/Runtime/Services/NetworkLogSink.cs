using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Engine;

public class NetworkLogSink : ILogSink, IDisposable {
    const int MaxDatagramBytes = 65_507;
    readonly UdpClient m_udpClient;
    readonly IPEndPoint m_remoteEndPoint;

    public NetworkLogSink(string ipAddress = "127.0.0.1", int port = 23942) {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "--log-port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int p)) {
                port = p;
            }
        }
        m_remoteEndPoint = new IPEndPoint(IPAddress.Parse(ipAddress), port);
        m_udpClient = new UdpClient(m_remoteEndPoint.AddressFamily);
    }

    public void Log(LogType type, string message) {
        try {
            string logEntry = $"[{DateTime.Now:HH:mm:ss.fff}] [{type}] {message}\n";
            if (type == LogType.Error) logEntry += new StackTrace().ToString();
            byte[] bytes = Encoding.UTF8.GetBytes(logEntry);
            int length = Math.Min(bytes.Length, MaxDatagramBytes);
            if (length < bytes.Length) {
                // 超过 UDP 负载上限时保留前缀，避免截断 UTF-8 字符。
                while ((bytes[length] & 0xc0) == 0x80) {
                    length--;
                }
            }

            ValueTask<int> send = m_udpClient.SendAsync(bytes.AsMemory(0, length), m_remoteEndPoint);
            if (send.IsCompletedSuccessfully) {
                _ = send.Result;
            }
            else {
                _ = ObserveSendAsync(send);
            }
        }
        catch {
        }
    }

    static async Task ObserveSendAsync(ValueTask<int> send) {
        try {
            await send.ConfigureAwait(false);
        }
        catch {
            // 日志接收端不可用时，其他接收器继续工作。
        }
    }

    public void Dispose() {
        m_udpClient.Dispose();
    }
}
