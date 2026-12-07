using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Survivalcraft.DedicatedServer;

internal sealed record DedicatedServerOptions(string World, string DataDirectory, IPAddress ListenAddress, int Port) {
    internal static DedicatedServerOptions Parse(string[] args) {
        string world = "World";
        string localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string dataDirectory = Path.Combine(string.IsNullOrEmpty(localData) ? AppContext.BaseDirectory : localData,
            "Survivalcraft.DedicatedServer");
        // 独立服务端默认监听所有 IPv4 网卡，部署到远程主机后无需额外参数才能接收外部连接。
        IPAddress address = IPAddress.Any;
        int port = 28887;

        for (int index = 0; index < args.Length; index += 2) {
            string option = args[index];
            if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]) || args[index + 1].StartsWith("--", StringComparison.Ordinal)) {
                throw new ArgumentException($"参数 {option} 需要一个值。");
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
                    address = IPAddress.TryParse(value, out IPAddress? parsed) && parsed.AddressFamily == AddressFamily.InterNetwork
                        ? parsed : throw new ArgumentException($"无效的监听 IPv4 地址 {value}。");
                    break;
                case "--port":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out port)
                        || port < 0
                        || port > ushort.MaxValue) {
                        throw new ArgumentException($"监听端口必须介于 0 和 {ushort.MaxValue} 之间。");
                    }
                    break;
                default:
                    throw new ArgumentException($"未知参数 {option}。");
            }
        }

        return new(world, Path.GetFullPath(dataDirectory), address, port);
    }
}
