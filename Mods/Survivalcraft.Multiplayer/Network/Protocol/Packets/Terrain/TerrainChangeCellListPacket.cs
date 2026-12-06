namespace Game.Network;

public struct CellChange {
    public int X;
    public int Y;
    public int Z;
    public long Value;
}


public class TerrainChangeCellListPacket : TerrainPacketBase {
    public const int MaximumCellChanges = 2048;
    public override byte ID => (byte)PacketType.TerrainChangeCellList;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;
    public List<CellChange> cellChanges = [];

    public TerrainChangeCellListPacket() { }

    public TerrainChangeCellListPacket(List<CellChange> changeList) {
        if (changeList == null || changeList.Count > MaximumCellChanges) {
            throw new ArgumentOutOfRangeException(nameof(changeList));
        }
        cellChanges = changeList;
    }

    public override void Serialize(PacketSerializer archive) {
        SerializeCellChangeList(archive, ref cellChanges);
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            return;
        }
        SubsystemTerrain subsystemTerrain = GameManager.Project?.FindSubsystem<SubsystemTerrain>();
        if (subsystemTerrain == null) {
            return;
        }
        foreach (CellChange cellChange in cellChanges) {
            ApplyCellChange(subsystemTerrain, cellChange);
        }
    }
}
