namespace Game.Network;

internal sealed class CreatureSoundPacket : Packet {
    public override byte ID => (byte)PacketType.CreatureSound;
    public override NetworkState MinNeedState => NetworkState.Playing;

    private int m_entityId;
    private ComponentCreatureSounds.SoundKind m_kind;

    public CreatureSoundPacket() { }

    public CreatureSoundPacket(int entityId, ComponentCreatureSounds.SoundKind kind) {
        m_entityId = entityId;
        m_kind = kind;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_entityId);
        byte kind = (byte)m_kind;
        archive.Value(ref kind);
        if (archive.IsReading) {
            m_kind = (ComponentCreatureSounds.SoundKind)kind;
        }
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            return;
        }

        var entity = GameManager.Project?.FindEntity(m_entityId);
        if (entity != null && entity.FindComponent<ComponentPlayer>() == null) {
            entity.FindComponent<ComponentCreatureSounds>()?.PlayReplicatedSound(m_kind);
        }
    }
}
