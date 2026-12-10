using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survivalcraft.Transport.Discovery;

public sealed record LanAdvertisement(Guid Id, int Port, string WorldName, string HostName, int PlayerCount, int Capacity);

public static class LanDiscoveryProtocol {
    public const int DefaultPort = 28886;
    public const int MaxAdvertisementBytes = 1024;

    public static ReadOnlySpan<byte> Probe => "SCAPI-LAN-1.9.5.1?"u8;

    public static byte[] WriteAdvertisement(LanAdvertisement advertisement) {
        ArgumentNullException.ThrowIfNull(advertisement);
        byte[] encoded = JsonSerializer.SerializeToUtf8Bytes(advertisement, LanDiscoveryJsonContext.Default.LanAdvertisement);
        if (encoded.Length > MaxAdvertisementBytes) {
            throw new ArgumentOutOfRangeException(nameof(advertisement),
                $"局域网房间通告不能超过 {MaxAdvertisementBytes} 字节。");
        }
        return encoded;
    }

    public static bool TryReadAdvertisement(ReadOnlySpan<byte> datagram, [NotNullWhen(true)] out LanAdvertisement? advertisement) {
        advertisement = null;
        if (datagram.IsEmpty || datagram.Length > MaxAdvertisementBytes) {
            return false;
        }

        try {
            LanAdvertisement? candidate = JsonSerializer.Deserialize(datagram, LanDiscoveryJsonContext.Default.LanAdvertisement);
            if (candidate == null || candidate.Id == Guid.Empty || candidate.Port is < 1 or > 65535
                || candidate.WorldName == null || candidate.HostName == null || candidate.PlayerCount < 0 || candidate.Capacity < 0) {
                return false;
            }
            advertisement = candidate;
            return true;
        }
        catch (JsonException) {
            return false;
        }
    }
}

[JsonSerializable(typeof(LanAdvertisement))]
internal sealed partial class LanDiscoveryJsonContext : JsonSerializerContext;
