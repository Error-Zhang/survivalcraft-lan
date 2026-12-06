using System.Diagnostics.CodeAnalysis;

namespace Survivalcraft.Transport;

public sealed class ConnectionRegistry<TId, TConnection> where TId : notnull where TConnection : class {
    private readonly Dictionary<TId, TConnection> m_connections = [];
    private readonly Dictionary<TConnection, TId> m_ids = new(ReferenceEqualityComparer.Instance);

    public IReadOnlyCollection<TConnection> Connections => m_connections.Values;

    public bool TryAdd(TId id, TConnection connection) {
        if (m_ids.ContainsKey(connection) || !m_connections.TryAdd(id, connection)) {
            return false;
        }
        m_ids.Add(connection, id);
        return true;
    }

    public bool TryGetConnection(TId id, [NotNullWhen(true)] out TConnection? connection) =>
        m_connections.TryGetValue(id, out connection);

    public bool TryGetId(TConnection connection, [MaybeNullWhen(false)] out TId id) =>
        m_ids.TryGetValue(connection, out id);

    public bool Remove(TId id, [NotNullWhen(true)] out TConnection? connection) {
        if (!m_connections.Remove(id, out connection)) {
            return false;
        }
        m_ids.Remove(connection);
        return true;
    }

    public void Clear() {
        m_connections.Clear();
        m_ids.Clear();
    }
}
