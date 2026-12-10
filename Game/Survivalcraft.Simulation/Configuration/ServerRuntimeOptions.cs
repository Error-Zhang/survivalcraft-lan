namespace Survivalcraft.Simulation.Configuration;

/// <summary>
/// 独立服务器和联机服务使用的运行时配置。
/// </summary>
public sealed record ServerRuntimeOptions {
    public int ServerPort { get; init; } = 28887;

    public int NetworkChunkSize { get; init; } = 4096;

    public bool AllowLanConnection { get; init; } = true;

    public string CenterServerUrl { get; init; } = "https://api.trk34.top";

    public void Validate() {
        if (ServerPort is < 0 or > 65535) {
            throw new ArgumentOutOfRangeException(nameof(ServerPort));
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(NetworkChunkSize);
        if (!Uri.TryCreate(CenterServerUrl, UriKind.Absolute, out Uri address)
            || address.Scheme is not ("http" or "https")) {
            throw new ArgumentException("中心服务地址必须是 HTTP 或 HTTPS 地址。", nameof(CenterServerUrl));
        }
    }
}

public static class ServerRuntimeOptionsDefaults {
    public static ServerRuntimeOptions Create() {
        ServerRuntimeOptions options = new();
        options.Validate();
        return options;
    }
}
