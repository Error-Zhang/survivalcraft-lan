using Engine;

namespace Game.Network;

public sealed class PlayerHammerChargePacket : PlayerPacketBase {
    public override byte ID => (byte)PacketType.PlayerHammerCharge;
    public override NetworkState MinNeedState => NetworkState.Playing;

    private HammerChargeAction m_action;
    private Vector3 m_direction;
    private float m_charge;

    public PlayerHammerChargePacket() { }

    public PlayerHammerChargePacket(ComponentPlayer player, HammerChargeAction action, Vector3 direction, float charge) {
        m_fromPlayerIndex = player.PlayerData.PlayerIndex;
        m_action = action;
        m_direction = direction;
        m_charge = charge;
    }

    public override void Serialize(PacketSerializer archive) {
        SerializePlayerId(archive, archive.IsWriting ? ResolvePlayer(m_fromPlayerIndex) : null);
        archive.Enum(ref m_action);
        if (m_action == HammerChargeAction.Release) {
            archive.Value(ref m_direction);
            archive.Value(ref m_charge);
        }
    }

    public override void Handle(bool isServer) {
        if (!TryResolvePlayerComponent(isServer, out ComponentPlayer player) || player.PlayerData.IsMainPlayer) {
            return;
        }
        player.EnqueueNetworkAction(new ComponentPlayer.HammerRequest(m_action, m_direction, m_charge, isServer ? BroadcastAccepted : null));
    }

    private void BroadcastAccepted(float charge) {
        m_charge = charge;
        QueuePlayerPacket(this, true);
    }
}
