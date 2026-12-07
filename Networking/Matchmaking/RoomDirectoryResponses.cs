using System.Text.Json.Serialization;

namespace Survivalcraft.Networking.Matchmaking;

public sealed record RelayCandidateResponse(
    string RelayId,
    string Host,
    int UdpPort,
    string? Region,
    string? Version,
    string Status,
    int Priority,
    int RoomCount,
    int PeerCount,
    int LastSeenSecondsAgo);

public sealed record RelayCandidatesResponse(RelayCandidateResponse[] Relays);

public sealed record RoomLookupResponse(
    string GlobalCode,
    DateTimeOffset ExpiresAtUtc,
    RoomRelayResponse[] Relays);

public sealed record RoomRelayResponse(
    string RelayId,
    string Host,
    int UdpPort,
    string RoomCode,
    string? Region,
    string? Version,
    int Priority);

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(RoomLookupResponse))]
[JsonSerializable(typeof(RelayCandidatesResponse))]
internal sealed partial class MatchmakingJsonContext : JsonSerializerContext;
