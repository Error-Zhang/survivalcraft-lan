using Engine;

namespace Game.Network;

public class PlayerInteractPacket : PlayerPacketBase {
    public override byte ID => (byte)PacketType.PlayerInteract;
    public ComponentPlayer.InteractEvent m_interactEvent;
    public ComponentPlayer.InteractAction m_action;
    public Ray3 m_netInteractRay;
    public TerrainRaycastResult? m_netInteractRaycast;
    public bool m_hasPlacePrediction;
    public int m_placeActionId;
    public CellFace m_placeCellFace;
    public long m_placeOldValue;
    public long m_placeExpectedValue;

    public PlayerInteractPacket() { }
    public PlayerInteractPacket(ComponentPlayer player) {
        m_fromPlayerIndex = player.PlayerData.PlayerIndex;
        m_interactEvent = player.interactEvent.interactEvent;
        m_action = player.interactEvent.action;
        m_netInteractRay = player.interactEvent.NetInteractRay;
        m_netInteractRaycast = player.interactEvent.NetPlaceRaycast;
        if (m_action == ComponentPlayer.InteractAction.Place
            && NetworkPlaceConfirmationRuntime.TryRegisterClientPrediction(
                player,
                out m_placeActionId,
                out ComponentMiner.PlacementOperation operation
            )) {
            m_hasPlacePrediction = true;
            m_placeCellFace = operation.CellFace;
            m_placeOldValue = operation.OldValue;
            m_placeExpectedValue = operation.Value;
        }
    }
    public override void Serialize(PacketSerializer archive) {
        SerializePlayerId(archive, archive.IsWriting ? ResolvePlayer(m_fromPlayerIndex) : null);
        archive.Enum(ref m_interactEvent);
        archive.Enum(ref m_action);
        archive.Value(ref m_netInteractRay);
        archive.Value(ref m_netInteractRaycast);
        archive.Value(ref m_hasPlacePrediction);
        archive.Value(ref m_placeActionId);
        archive.Value(ref m_placeCellFace);
        archive.Value(ref m_placeOldValue);
        archive.Value(ref m_placeExpectedValue);
    }
    internal static bool HasAction(ComponentPlayer.InteractEvent interactEvent, ComponentPlayer.InteractAction action) =>
        interactEvent == ComponentPlayer.InteractEvent.Start && action != ComponentPlayer.InteractAction.None;

    public override void Handle(bool isServer) {
        if (!HasAction(m_interactEvent, m_action) || !TryResolvePlayerComponent(isServer, out ComponentPlayer player)) {
            return;
        }
        player.EnqueueNetworkAction(new ComponentPlayer.InteractEventItem {
            interactEvent = m_interactEvent,
            action = m_action,
            NetInteractRay = m_netInteractRay,
            NetPlaceRaycast = m_netInteractRaycast,
            HasPlacePrediction = m_hasPlacePrediction,
            PlaceActionId = m_placeActionId,
            PlaceCellFace = m_placeCellFace,
            PlaceOldValue = m_placeOldValue,
            PlaceExpectedValue = m_placeExpectedValue
        });
        QueuePlayerPacket(this, isServer);
    }
}


