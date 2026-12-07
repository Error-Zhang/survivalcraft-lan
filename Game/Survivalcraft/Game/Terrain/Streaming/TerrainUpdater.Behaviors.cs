using Engine;
using Engine.Voxels;

namespace Game;

public partial class TerrainUpdater {
    public virtual void NotifyBlockBehaviors(TerrainColumn column) {
        if (!column.AreBehaviorsNotified) {
            column.AreBehaviorsNotified = true;
            NotifyColumnInitialized(column);
        }

        uint pendingSections = GetResidentSectionMask(column) & ~column.NotifiedSectionMask;
        for (int section = 0; section < TerrainColumn.SlicesCount; section++) {
            uint sectionBit = 1u << section;
            if ((pendingSections & sectionBit) == 0) {
                continue;
            }
            column.NotifiedSectionMask |= sectionBit;
            VoxelChunk stored = column.GetStoredVoxelChunk(section);
            if (stored != null && (!stored.TryGetUniformValue(out VoxelValue uniform) || uniform.BlockId != BuiltInBlocks.Air)) {
                bool restored = column.UsesLocalSectionStreaming ? (column.RestoredSectionMask & sectionBit) != 0 : column.IsLoaded;
                NotifySectionBlocks(column, section, restored);
            }

            // 明确驻留的空气分段同样就绪。方块生成回调完成后再通知区段订阅者。
            m_subsystemTerrain.NotifySectionReady(new Point3(column.Coords.X, section, column.Coords.Y));
        }
    }

    void NotifyColumnInitialized(TerrainColumn column) {
        foreach (Action<TerrainColumn> handler in Delegate.EnumerateInvocationList(ChunkInitialized)) {
            try {
                handler(column);
            }
            catch (Exception error) {
                Log.Error($"Terrain initialization callback {handler.Method.Name} failed at {column.Coords}: {error}");
            }
        }
        foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.BlockBehaviors) {
            try {
                behavior.OnChunkInitialized(column);
            }
            catch (Exception error) {
                Log.Error($"Terrain initialization behavior {behavior.GetType().Name} failed at {column.Coords}: {error}");
            }
        }
    }

    void NotifySectionBlocks(TerrainColumn column, int section, bool restored) {
        int bottom = section * VoxelChunk.Size;
        int top = bottom + VoxelChunk.Size;
        for (int localX = 0; localX < TerrainColumn.Size; localX++) {
            int x = column.Origin.X + localX;
            for (int localZ = 0; localZ < TerrainColumn.Size; localZ++) {
                int z = column.Origin.Y + localZ;
                int index = TerrainColumn.CalculateCellIndex(localX, bottom, localZ);
                for (int y = bottom; y < top; y++) {
                    long value = column.GetCellValueFast(index++);
                    int contents = Terrain.ExtractContents(value);
                    if (contents == BuiltInBlocks.Air) {
                        continue;
                    }
                    foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                        try {
                            behavior.OnBlockGenerated(value, x, y, z, restored);
                        }
                        catch (Exception error) {
                            Log.Error($"Generated block behavior {behavior.GetType().Name} failed at ({x}, {y}, {z}): {error}");
                        }
                    }
                }
            }
        }
    }
}
