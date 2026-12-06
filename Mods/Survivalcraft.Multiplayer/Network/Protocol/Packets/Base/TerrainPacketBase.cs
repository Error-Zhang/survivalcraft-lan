using Engine;
using Engine.Voxels;

namespace Game.Network;

public abstract class TerrainPacketBase : Packet {
    public override byte Channel => NetworkChannels.Terrain;

    public static void SerializeCellChangeList(PacketSerializer archive, ref List<CellChange> cellChanges) {
        int count = archive.IsWriting ? cellChanges.Count : 0;
        archive.Value(ref count);
        if (count < 0 || count > TerrainChangeCellListPacket.MaximumCellChanges) {
            throw new InvalidDataException($"地形单元格变化数量无效：{count}。");
        }
        if (archive.IsReading) {
            cellChanges = new List<CellChange>(count);
        }
        for (int i = 0; i < count; i++) {
            CellChange change = archive.IsWriting ? cellChanges[i] : default;
            archive.Value(ref change.X);
            archive.Value(ref change.Y);
            archive.Value(ref change.Z);
            archive.Value(ref change.Value);
            if (archive.IsReading) {
                cellChanges.Add(change);
            }
        }
    }

    protected static void ApplyCellChange(SubsystemTerrain terrain, in CellChange change) {
        Point3 coordinates = VoxelChunk.GetChunkCoordinates(new Point3(change.X, change.Y, change.Z));
        // 未加载分段以后收到的权威快照已包含这次变化。
        if (!terrain.TerrainUpdater.IsNetworkSectionLoaded(coordinates)) {
            return;
        }
        terrain.ChangeCell(change.X, change.Y, change.Z, change.Value, true, movingBlock: null, fromNetwork: true);
        NetworkDigConfirmationRuntime.ObserveClientTerrainChange(change.X, change.Y, change.Z, change.Value);
        NetworkPlaceConfirmationRuntime.ObserveClientTerrainChange(change.X, change.Y, change.Z, change.Value);
    }
}
