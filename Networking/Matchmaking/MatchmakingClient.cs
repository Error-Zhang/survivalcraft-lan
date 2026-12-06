using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Survivalcraft.Networking.Matchmaking;

public sealed class MatchmakingClient(Func<string, Task<byte[]>> download) {
    static readonly JsonSerializerOptions s_jsonOptions = new() { PropertyNameCaseInsensitive = true };

    readonly Func<string, Task<byte[]>> m_download = download ?? throw new ArgumentNullException(nameof(download));

    public async Task<(IPEndPoint EndPoint, string RoomCode)> ResolveRoomAsync(string? centerUrl, string globalCode) {
        if (string.IsNullOrWhiteSpace(globalCode)) {
            throw new ArgumentException("Global code is empty.", nameof(globalCode));
        }

        string baseUrl = NormalizeCenterUrl(centerUrl);
        if (string.IsNullOrWhiteSpace(baseUrl)) {
            throw new InvalidOperationException("Center server URL is not configured.");
        }

        string code = globalCode.Trim().Replace("-", string.Empty).Replace(" ", string.Empty).ToUpperInvariant();
        byte[] data = await m_download($"{baseUrl}/api/v1/rooms/{Uri.EscapeDataString(code)}");
        RoomLookupResponse response = JsonSerializer.Deserialize<RoomLookupResponse>(data, s_jsonOptions)
            ?? throw new InvalidOperationException("Center server returned an empty response.");
        RoomRelayResponse relay = response.Relays?.MinBy(relay => relay.Priority)
            ?? throw new InvalidOperationException("Center server did not return a relay endpoint.");

        return (await ResolveEndpointAsync(relay.Host, relay.UdpPort), relay.RoomCode);
    }

    public async Task<IPEndPoint> FindRelayEndPointAsync(string? centerUrl, int rank = 1) {
        if (rank < 1) {
            throw new ArgumentOutOfRangeException(nameof(rank), "Relay rank is 1-based.");
        }

        string baseUrl = NormalizeCenterUrl(centerUrl);
        RelayCandidateResponse[] candidates = string.IsNullOrWhiteSpace(baseUrl) ? [] : await GetCandidatesAsync(baseUrl);

        RelayCandidateResponse candidate = candidates
            .Where(candidate => !string.Equals(candidate.Status, "Busy", StringComparison.OrdinalIgnoreCase))
            .OrderBy(candidate => candidate.Priority)
            .ThenBy(candidate => candidate.RoomCount)
            .ThenBy(candidate => candidate.PeerCount)
            .ThenBy(candidate => candidate.LastSeenSecondsAgo)
            .ElementAtOrDefault(rank - 1)
            ?? throw new InvalidOperationException($"Center server did not return relay candidate rank {rank}.");

        return await ResolveEndpointAsync(candidate.Host, candidate.UdpPort);
    }

    async Task<RelayCandidateResponse[]> GetCandidatesAsync(string baseUrl) {
        byte[] data = await m_download($"{baseUrl}/api/v1/relays/candidates");
        return JsonSerializer.Deserialize<RelayCandidatesResponse>(data, s_jsonOptions)?.Relays ?? [];
    }

    static async Task<IPEndPoint> ResolveEndpointAsync(string host, int port) {
        if (!IPAddress.TryParse(host, out IPAddress? address)) {
            IPAddress[] addresses = await Dns.GetHostAddressesAsync(host);
            address = addresses.FirstOrDefault(address => address.AddressFamily == AddressFamily.InterNetwork)
                ?? addresses.FirstOrDefault()
                ?? throw new InvalidOperationException($"Could not resolve relay host: {host}");
        }
        return new IPEndPoint(address, port);
    }

    static string NormalizeCenterUrl(string? centerUrl) => centerUrl?.Trim().TrimEnd('/') ?? string.Empty;
}
