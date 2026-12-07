using Engine;

namespace Game.Network;

/// <summary>
/// Coalesces authoritative terrain changes produced during one game update.
/// CommandBlock and ordinary gameplay therefore share one bounded wire path.
/// </summary>
public static class TerrainChangeBatchRuntime {
    private static Dictionary<(int X, int Y, int Z), long> s_pending = [];
    private static Dictionary<(int X, int Y, int Z), long> s_recycled = [];

    public static void Enqueue(int x, int y, int z, long value) {
        if (!NetworkManager.IsServerRunning) {
            return;
        }

        s_pending[(x, y, z)] = value;
    }

    public static void Flush() {
        if (s_pending.Count == 0) {
            return;
        }

        Dictionary<(int X, int Y, int Z), long> pending = s_pending;
        s_pending = s_recycled;
        s_recycled = pending;
        s_pending.Clear();
        List<CellChange> batch = null;
        int batchCount = 0;
        foreach (((int x, int y, int z) coordinates, long value) in pending) {
            (batch ??= new(TerrainChangeCellListPacket.MaximumCellChanges)).Add(new CellChange {
                X = coordinates.x,
                Y = coordinates.y,
                Z = coordinates.z,
                Value = value
            });
            batchCount++;
            if (batchCount < TerrainChangeCellListPacket.MaximumCellChanges) {
                continue;
            }
            NetworkManager.Queue(new TerrainChangeCellListPacket(batch));
            batch = null;
            batchCount = 0;
        }
        if (batchCount > 0) {
            NetworkManager.Queue(new TerrainChangeCellListPacket(batch));
        }
    }

    public static void Clear() {
        s_pending.Clear();
        s_recycled.Clear();
    }
}
