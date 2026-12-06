using GameEntitySystem;

namespace Game.Network;

public class EntityRemovePacket : Packet {
    public override byte ID => (byte)PacketType.EntityRemove;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;
    public int m_entityId;

    public EntityRemovePacket() {
    }

    public EntityRemovePacket(int id) {
        m_entityId = id;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_entityId);
    }

    public override void Handle(bool isServer) {
        if (isServer) return;
        Project project = GameManager.Project;
        Entity entity = project.FindEntity(m_entityId);
        if (entity != null) {
            project.RemoveEntity(entity, true);
        }
    }
}

