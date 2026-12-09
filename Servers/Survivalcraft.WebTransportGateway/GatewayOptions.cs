using System.Net;
using System.Net.Sockets;

sealed record GatewayOptions(
    int Port,
    string CertificatePath,
    string CertificatePassword,
    string AllowedOrigin,
    IPEndPoint RelayEndpoint) {
    public static GatewayOptions FromEnvironment() {
        int port = ReadPort("SC_WEBTRANSPORT_PORT", 28901);
        string certificatePath = Required("SC_WEBTRANSPORT_CERTIFICATE");
        string certificatePassword = Environment.GetEnvironmentVariable("SC_WEBTRANSPORT_CERTIFICATE_PASSWORD") ?? string.Empty;
        string allowedOrigin = Required("SC_WEBTRANSPORT_ALLOWED_ORIGIN");
        string relayHost = Environment.GetEnvironmentVariable("SC_RELAY_HOST") ?? "127.0.0.1";
        int relayPort = ReadPort("SC_RELAY_PORT", 28888);
        IPAddress[] addresses = Dns.GetHostAddresses(relayHost);
        IPAddress address = addresses.FirstOrDefault(item => item.AddressFamily == AddressFamily.InterNetwork)
            ?? throw new InvalidOperationException($"中继地址没有可用的 IPv4 地址：{relayHost}");
        return new(port, certificatePath, certificatePassword, allowedOrigin, new IPEndPoint(address, relayPort));
    }

    static int ReadPort(string name, int fallback) {
        string? value = Environment.GetEnvironmentVariable(name);
        return int.TryParse(value, out int port) && port is >= 1 and <= ushort.MaxValue ? port : fallback;
    }

    static string Required(string name) => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
        ? Environment.GetEnvironmentVariable(name)!
        : throw new InvalidOperationException($"缺少环境变量 {name}。");
}
