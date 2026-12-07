using Engine;

namespace Game.Network;

internal sealed class TerrainSyncShaftsPacket : TerrainPacketBase {
    internal const int MaximumChanges = 512;

    TerrainShaftChange[] m_changes = [];

    public override byte ID => (byte)PacketType.TerrainSyncShafts;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;

    public TerrainSyncShaftsPacket() { }

    internal TerrainSyncShaftsPacket(TerrainShaftChange[] changes) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(changes.Length, MaximumChanges);
        m_changes = changes;
    }

    public override void Serialize(PacketSerializer archive) {
        ushort count = (ushort)m_changes.Length;
        archive.Value(ref count);
        if (count > MaximumChanges) {
            throw new InvalidDataException($"地形列元数据变更数量无效：{count}。");
        }
        if (archive.IsReading) {
            m_changes = new TerrainShaftChange[count];
        }

        for (int i = 0; i < count; i++) {
            TerrainShaftChange change = m_changes[i];
            Point2 column = change.Column;
            byte index = change.Index;
            int value = change.Value;
            archive.Value(ref column);
            archive.Value(ref index);
            archive.Value(ref value);
            if (archive.IsReading) {
                m_changes[i] = new TerrainShaftChange(column, index, value);
            }
        }
    }

    public override void Handle(bool isServer) {
        if (!isServer) {
            GameManager.Project?.FindSubsystem<SubsystemTerrain>()?.TerrainUpdater.ApplyNetworkShaftChanges(m_changes);
        }
    }
}
