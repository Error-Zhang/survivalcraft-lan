using Engine;

namespace Game.Network;

/// <summary>
/// Coalesces authoritative terrain changes produced during one game update.
/// CommandBlock and ordinary gameplay therefore share one bounded wire path.
/// </summary>
public static class TerrainChangeBatchRuntime {
    private static readonly Dictionary<(int X, int Y, int Z), long> s_pending = [];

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

        List<CellChange> batch = null;
        int batchCount = 0;
        try {
            foreach (((int x, int y, int z) coordinates, long value) in s_pending) {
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
        finally {
            s_pending.Clear();
        }
    }

    public static void Clear() {
        s_pending.Clear();
    }
}
