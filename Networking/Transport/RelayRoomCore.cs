namespace Survivalcraft.Transport;

/// <summary>
/// 与具体网络载体无关的中继房间成员管理。
/// 连接适配器只负责收发字节，房间核心负责连接编号和成员生命周期。
/// </summary>
public sealed class RelayRoomCore<TConnection> where TConnection : class {
    readonly Dictionary<string, RelayRoom<TConnection>> m_rooms = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<TConnection, RelayRoom<TConnection>> m_memberships = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyCollection<RelayRoom<TConnection>> Rooms => m_rooms.Values;

    public bool ContainsRoom(string code) => !string.IsNullOrWhiteSpace(code) && m_rooms.ContainsKey(code);

    public bool TryCreateRoom(string code, TConnection host, out RelayRoom<TConnection> room) {
        room = default!;
        if (string.IsNullOrWhiteSpace(code)
            || host == null
            || m_memberships.ContainsKey(host)) {
            return false;
        }

        room = new RelayRoom<TConnection>(code, host);
        if (!m_rooms.TryAdd(code, room)) {
            room = default!;
            return false;
        }

        m_memberships.Add(host, room);
        return true;
    }

    public bool TryGetRoom(TConnection connection, out RelayRoom<TConnection> room) {
        if (connection != null && m_memberships.TryGetValue(connection, out RelayRoom<TConnection>? found)) {
            room = found;
            return true;
        }
        room = default!;
        return false;
    }

    public bool TryJoinRoom(
        string code,
        TConnection peer,
        int maximumPeers,
        out RelayRoom<TConnection> room,
        out int connectionId) {
        room = default!;
        connectionId = 0;
        if (peer == null
            || maximumPeers <= 0
            || string.IsNullOrWhiteSpace(code)
            || !m_rooms.TryGetValue(code, out RelayRoom<TConnection>? found)
            || m_memberships.ContainsKey(peer)
            || found.Peers.Connections.Count >= maximumPeers) {
            room = default!;
            return false;
        }
        room = found;

        for (int attempts = 0; attempts < int.MaxValue; attempts++) {
            int candidate = room.NextConnectionId;
            room.NextConnectionId = candidate == int.MaxValue ? 1 : candidate + 1;
            if (candidate <= 0 || !room.Peers.TryAdd(candidate, peer)) {
                continue;
            }

            m_memberships.Add(peer, room);
            connectionId = candidate;
            return true;
        }

        room = default!;
        return false;
    }

    public bool TryRemove(TConnection connection, out RelayRoomRemoval<TConnection> removal) {
        removal = default;
        if (connection == null || !m_memberships.Remove(connection, out RelayRoom<TConnection>? room)) {
            return false;
        }

        if (ReferenceEquals(room.Host, connection)) {
            TConnection[] peers = room.Peers.Connections.ToArray();
            foreach (TConnection peer in peers) {
                m_memberships.Remove(peer);
            }
            room.Peers.Clear();
            m_rooms.Remove(room.Code);
            removal = new RelayRoomRemoval<TConnection>(room, true, 0, peers);
            return true;
        }

        if (!room.Peers.TryGetId(connection, out int connectionId)
            || !room.Peers.Remove(connectionId, out _)) {
            m_memberships[connection] = room;
            return false;
        }

        removal = new RelayRoomRemoval<TConnection>(room, false, connectionId, Array.Empty<TConnection>());
        return true;
    }

    public void Clear() {
        m_memberships.Clear();
        m_rooms.Clear();
    }
}

public sealed class RelayRoom<TConnection>(string code, TConnection host) where TConnection : class {
    public string Code { get; } = code;
    public TConnection Host { get; } = host;
    public string? GlobalCode { get; set; }
    public DateTime LastHeartbeatUtc { get; set; } = DateTime.MinValue;
    public int NextConnectionId { get; set; } = 1;
    public ConnectionRegistry<int, TConnection> Peers { get; } = new();
}

public readonly record struct RelayRoomRemoval<TConnection>(
    RelayRoom<TConnection> Room,
    bool HostRemoved,
    int ConnectionId,
    IReadOnlyList<TConnection> DisconnectedPeers) where TConnection : class;
