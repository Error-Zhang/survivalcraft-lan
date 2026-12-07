using Engine;
using TemplatesDatabase;

namespace Game.Network;

public class PlayerDigPacket : PlayerPacketBase {
    public override byte ID => (byte)PacketType.PlayerDig;
    public ComponentPlayer.DigEvent m_digEvent;
    public Ray3? m_netDigRay;
    public TerrainRaycastResult? m_netDigRaycast;
    public bool m_hasDigTarget;
    public CellFace m_digTarget;
    public long m_digOldValue;
    public long m_digExpectedValue;
    public PlayerDigPacket() { }
    public PlayerDigPacket(ComponentPlayer player) {
        m_fromPlayerIndex = player.PlayerData.PlayerIndex;
        m_digEvent = player.digEvent.digEvent;
        m_netDigRay = player.digEvent.NetDigRay;
        m_netDigRaycast = player.digEvent.NetDigRaycast;
        m_hasDigTarget = player.digEvent.HasDigTarget;
        m_digTarget = player.digEvent.DigTarget;
        m_digOldValue = player.digEvent.DigOldValue;
        m_digExpectedValue = player.digEvent.DigExpectedValue;
    }
    public override void Serialize(PacketSerializer archive) {
        SerializePlayerId(archive, archive.IsWriting ? ResolvePlayer(m_fromPlayerIndex) : null);
        archive.Enum(ref m_digEvent);
        archive.Value(ref m_netDigRay);
        archive.Value(ref m_netDigRaycast);
        archive.Value(ref m_hasDigTarget);
        archive.Value(ref m_digTarget);
        archive.Value(ref m_digOldValue);
        archive.Value(ref m_digExpectedValue);
    }
    public override void Handle(bool isServer) {
        if (!TryResolvePlayerComponent(isServer, out ComponentPlayer player)) return;
        player.EnqueueNetworkAction(new ComponentPlayer.DigEventItem {
            digEvent = m_digEvent,
            NetDigRay = m_netDigRay,
            NetDigRaycast = m_netDigRaycast,
            HasDigTarget = m_hasDigTarget,
            DigTarget = m_digTarget,
            DigOldValue = m_digOldValue,
            DigExpectedValue = m_digExpectedValue
        });
        QueuePlayerPacket(this, isServer);
    }
}


