using Engine;
using GameEntitySystem;

namespace Game.Network;

public class ActiveSlotChangePacket : Packet {
    public override byte ID => (byte)PacketType.ActiveSlotChange;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;
    public int m_inventoryId;
    public int m_activeSlotIndex;

    public ActiveSlotChangePacket() {
    }

    public ActiveSlotChangePacket(IInventory inventory) {
        m_inventoryId = inventory.Id;
        m_activeSlotIndex = inventory.ActiveSlotIndex;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref m_inventoryId);
        archive.Value(ref m_activeSlotIndex);
    }

    public override void Handle(bool isServer) {
        var subsystemInventories = GameManager.Project.FindSubsystem<SubsystemInventories>();
        IInventory inventory = subsystemInventories.GetInventoryById(m_inventoryId);
        if (inventory is Component component
            && component.Entity.FindComponent<ComponentPlayer>() is ComponentPlayer player
            && ReferenceEquals(player.ComponentMiner.Inventory, inventory)) {
            if (isServer && !PlayerPacketBase.ValidateServerSender(player.PlayerData, From)) {
                return;
            }
            player.EnqueueNetworkAction(new ComponentPlayer.SelectSlotRequest(inventory, m_activeSlotIndex));
            PlayerPacketBase.QueuePlayerPacket(this, isServer);
        }
    }
}

