namespace Engine.Voxels;

public interface IVoxelFluidColumn {
    int GetBlockId(int y);

    bool IsFluid(int blockId);

    void Fill(int y, int fluidBlockId);
}

public static class VoxelFluid {
    // 从高处向低处处理半开区间，并返回底格方块编号，供下一段延续流体。
    public static int PropagateDown<TColumn>(ref TColumn column, int bottomY, int topYExclusive, int blockAbove)
        where TColumn : struct, IVoxelFluidColumn {
        ArgumentOutOfRangeException.ThrowIfLessThan(topYExclusive, bottomY);
        int current = blockAbove;
        for (int y = topYExclusive; y > bottomY;) {
            y--;
            int blockId = column.GetBlockId(y);
            if (blockId == 0 && current != 0 && column.IsFluid(current)) {
                column.Fill(y, current);
            }
            else {
                current = blockId;
            }
        }
        return current;
    }
}
