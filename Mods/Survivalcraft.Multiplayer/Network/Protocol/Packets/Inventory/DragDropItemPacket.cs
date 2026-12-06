namespace Game.Network;

public class DragDropItemPacket : Packet {
    public override byte ID => (byte)PacketType.DragDropItem;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;
    public int fromInventoryId;
    public int fromSlotIndex;
    public int toInventoryId;
    public int toSlotIndex;
    public DragMode dragMode;
    public bool processingOnly;
    public int requestedDragCount;

    public DragDropItemPacket() {
    }

    public DragDropItemPacket(IInventory from, int fromIndex, DragMode mode, IInventory to, int toIndex, bool proc, int count) {
        fromInventoryId = from.Id;
        fromSlotIndex = fromIndex;
        dragMode = mode;
        toInventoryId = to.Id;
        toSlotIndex = toIndex;
        processingOnly = proc;
        requestedDragCount = count;
    }

    public override void Serialize(PacketSerializer archive) {
        archive.Value(ref fromInventoryId);
        archive.Value(ref fromSlotIndex);
        archive.Enum(ref dragMode);
        archive.Value(ref toInventoryId);
        archive.Value(ref toSlotIndex);
        archive.Value(ref processingOnly);
        archive.Value(ref requestedDragCount);
    }

    public override void Handle(bool isServer) {
        if (!isServer) return;
        var subsystemInventories = GameManager.Project.FindSubsystem<SubsystemInventories>();
        IInventory from = subsystemInventories.GetInventoryById(fromInventoryId);
        IInventory to = subsystemInventories.GetInventoryById(toInventoryId);
        if (from == null || to == null) {
            InventoryPacketHelpers.QueueInventorySync(from, to, From);
            return;
        }
        if (PlayerDragDropPacket.IsOwnedByOtherPlayer(from, From, out _)
            || PlayerDragDropPacket.IsOwnedByOtherPlayer(to, From, out _)) {
            InventoryPacketHelpers.QueueInventorySync(from, to, From);
            return;
        }
        if (requestedDragCount <= 0
            || !InventoryPacketHelpers.IsSlotIndexValid(from, fromSlotIndex)
            || !InventoryPacketHelpers.IsSlotIndexValid(to, toSlotIndex)) {
            InventoryPacketHelpers.QueueInventorySync(from, to, From);
            return;
        }
        long sourceSlotValue = from.GetSlotValue(fromSlotIndex);
        int targetSlotProcessCapacity = to.GetSlotProcessCapacity(toSlotIndex, sourceSlotValue);
        if (targetSlotProcessCapacity > 0) {
            InventoryTransfer.Process(from, fromSlotIndex, to, toSlotIndex, requestedDragCount, targetSlotProcessCapacity);
        }
        else if (!processingOnly) {
            int targetSlotCount = to.GetSlotCount(toSlotIndex);
            if ((targetSlotCount == 0 || sourceSlotValue == to.GetSlotValue(toSlotIndex))
                && targetSlotCount < to.GetSlotCapacity(toSlotIndex, sourceSlotValue)) {
                InventoryTransfer.Move(from, fromSlotIndex, to, toSlotIndex, requestedDragCount);
            }
            else {
                int dragCount = Math.Min(requestedDragCount, from.GetSlotCount(fromSlotIndex));
                InventoryTransfer.Swap(from, fromSlotIndex, to, toSlotIndex, dragCount);
            }
        }
        InventoryPacketHelpers.QueueInventoryTransferSync(from, to);
    }
}

