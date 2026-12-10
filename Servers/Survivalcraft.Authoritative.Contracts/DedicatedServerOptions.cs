using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace Survivalcraft.Authoritative.Contracts;

/// <summary>
/// 专用服务器进程的部署参数。
/// </summary>
public sealed record DedicatedServerOptions(
    string World,
    string DataDirectory,
    IPAddress ListenAddress,
    int Port) {
    /// <summary>
    /// 权威世界的自动存档间隔。由会话 Tick 时间推进，不依赖系统墙上时钟。
    /// </summary>
    public TimeSpan AutosaveInterval { get; init; } = TimeSpan.FromSeconds(60);

    public static DedicatedServerOptions Parse(string[] args) {
        ArgumentNullException.ThrowIfNull(args);

        string world = "World";
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dataDirectory = Path.Combine(
            string.IsNullOrEmpty(localData) ? AppContext.BaseDirectory : localData,
            "Survivalcraft.DedicatedServer");
        // 独立服务端默认监听所有 IPv4 网卡，部署到远程主机后无需额外参数才能接收外部连接。
        IPAddress address = IPAddress.Any;
        int port = 28887;
        TimeSpan autosaveInterval = TimeSpan.FromSeconds(60);

        for (int index = 0; index < args.Length; index += 2) {
            string option = args[index];
            if (index + 1 >= args.Length
                || string.IsNullOrWhiteSpace(args[index + 1])
                || args[index + 1].StartsWith("--", StringComparison.Ordinal)) {
                throw new ArgumentException($"参数 {option} 需要一个值。", nameof(args));
            }

            string value = args[index + 1];
            switch (option) {
                case "--world":
                    world = value;
                    break;
                case "--data-dir":
                    dataDirectory = value;
                    break;
                case "--listen-address":
                    address = IPAddress.TryParse(value, out IPAddress? parsed)
                        && parsed.AddressFamily == AddressFamily.InterNetwork
                        ? parsed
                        : throw new ArgumentException($"无效的监听 IPv4 地址 {value}。", nameof(args));
                    break;
                case "--port":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port)
                        || port < 0
                        || port > ushort.MaxValue) {
                        throw new ArgumentException($"监听端口必须介于 0 和 {ushort.MaxValue} 之间。", nameof(args));
                    }
                    break;
                case "--autosave-interval":
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                        || !double.IsFinite(seconds)
                        || seconds <= 0d
                        || seconds > TimeSpan.MaxValue.TotalSeconds) {
                        throw new ArgumentException("自动存档间隔必须是有限的正数秒数。", nameof(args));
                    }
                    autosaveInterval = TimeSpan.FromSeconds(seconds);
                    break;
                default:
                    throw new ArgumentException($"未知参数 {option}。", nameof(args));
            }
        }

        return new(world, Path.GetFullPath(dataDirectory), address, port) {
            AutosaveInterval = autosaveInterval
        };
    }
}
