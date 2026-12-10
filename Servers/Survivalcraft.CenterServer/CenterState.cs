#nullable enable

using System.Collections.Concurrent;
using System.Security.Cryptography;

public sealed partial record CenterServerOptions(
    string? RelayToken,
    string? AdminToken,
    int RelayHeartbeatTimeoutSeconds,
    int RoomTtlSeconds,
    int MaxRoomTtlSeconds,
    int RoomHeartbeatIntervalSeconds,
    int RelayBusyRoomCount,
    int RelayBusyPeerCount,
    int CodeLength);

public sealed class CenterState {
    private const string CodeAlphabet = "0123456789";
    private readonly Lock m_stateLock = new();
    private readonly ConcurrentDictionary<string, int> m_relayRoomCounts = new(StringComparer.OrdinalIgnoreCase);

    public ConcurrentDictionary<string, RelayEntry> Relays { get; } = new(StringComparer.OrdinalIgnoreCase);
    public ConcurrentDictionary<string, RoomEntry> Rooms { get; } = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<RelayEntry> GetActiveRelays(CenterServerOptions options, DateTimeOffset now) {
        return Relays.Values.Where(r => r.Enabled && now - r.LastSeenUtc <= TimeSpan.FromSeconds(options.RelayHeartbeatTimeoutSeconds));
    }

    public RoomEntry CreateRoom(
        int codeLength,
        string relayId,
        string relayRoomCode,
        int maxPlayers,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc) {
        for (int attempt = 0; attempt < 64; attempt++) {
            string code = RandomCode(codeLength);
            RoomEntry room = new(code, relayId, relayRoomCode, maxPlayers, createdAtUtc, expiresAtUtc);
            if (Rooms.TryAdd(code, room)) {
                AddRoomToRelay(relayId);
                return room;
            }
        }
        throw new InvalidOperationException("Unable to create a unique global code.");
    }

    public void AddRoomToRelay(string relayId) {
        lock (m_stateLock) {
            m_relayRoomCounts.AddOrUpdate(relayId, 1, static (_, count) => count + 1);
            UpdateRelayRoomCount(relayId);
        }
    }

    public void RemoveRoomFromRelay(string relayId) {
        lock (m_stateLock) {
            m_relayRoomCounts.AddOrUpdate(relayId, 0, static (_, current) => Math.Max(0, current - 1));
            UpdateRelayRoomCount(relayId);
        }
    }

    public void UpdateRelayHeartbeat(RelayEntry heartbeat) {
        lock (m_stateLock) {
            int roomCount = m_relayRoomCounts.GetOrAdd(heartbeat.RelayId, heartbeat.RoomCount);
            Relays[heartbeat.RelayId] = heartbeat with { RoomCount = roomCount };
        }
    }

    void UpdateRelayRoomCount(string relayId) {
        if (Relays.TryGetValue(relayId, out RelayEntry? relay)
            && m_relayRoomCounts.TryGetValue(relayId, out int roomCount)) {
            Relays.TryUpdate(relayId, relay with { RoomCount = roomCount }, relay);
        }
    }

    public void PruneExpired(CenterServerOptions options, DateTimeOffset now) {
        foreach ((string code, RoomEntry room) in Rooms) {
            if (room.ExpiresAtUtc <= now && Rooms.TryRemove(code, out RoomEntry? removed)) {
                RemoveRoomFromRelay(removed.RelayId);
            }
        }

        TimeSpan relayTimeout = TimeSpan.FromSeconds(options.RelayHeartbeatTimeoutSeconds * 2);
        foreach ((string relayId, RelayEntry relay) in Relays) {
            if (now - relay.LastSeenUtc > relayTimeout) {
                RemoveExpiredRelay(relayId, relay);
            }
        }
    }

    void RemoveExpiredRelay(string relayId, RelayEntry relay) {
        lock (m_stateLock) {
            if (!Relays.TryRemove(new KeyValuePair<string, RelayEntry>(relayId, relay))) {
                return;
            }

            foreach ((string code, RoomEntry room) in Rooms) {
                if (string.Equals(room.RelayId, relayId, StringComparison.OrdinalIgnoreCase)) {
                    Rooms.TryRemove(new KeyValuePair<string, RoomEntry>(code, room));
                }
            }
            m_relayRoomCounts.TryRemove(relayId, out _);
        }
    }

    static string RandomCode(int length) {
        Span<char> chars = stackalloc char[length];
        for (int i = 0; i < chars.Length; i++) {
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        }
        return new string(chars);
    }
}

public sealed record RelayEntry(
    string RelayId,
    string PublicHost,
    int UdpPort,
    string? Region,
    string? Version,
    int RoomCount,
    int PeerCount,
    int Priority,
    bool Enabled,
    DateTimeOffset LastSeenUtc);

public sealed record RoomEntry(
    string GlobalCode,
    string RelayId,
    string RelayRoomCode,
    int MaxPlayers,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ExpiresAtUtc);
