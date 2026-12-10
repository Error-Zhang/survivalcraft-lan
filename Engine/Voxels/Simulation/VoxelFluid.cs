namespace Engine.Voxels.Simulation;

public static class VoxelFluid {
    const int ShaftCount = VoxelChunk.Size * VoxelChunk.Size;

    // 竖列按 Z、X 排列。carry 输入来自上方分段，输出供下一段使用，0 表示无流体。
    // 流体表按方块编号索引，缺项表示非流体。调用方在处理分段期间须独占写入。
    public static VoxelChunk PropagateSectionDown<TKind>(Point3 coordinates, VoxelChunk section,
        ReadOnlySpan<TKind> fluidKinds, Span<int> carry, bool writeCells) where TKind : class {
        ArgumentOutOfRangeException.ThrowIfLessThan(carry.Length, ShaftCount, nameof(carry));
        carry = carry[..ShaftCount];
        if (section == null) {
            return writeCells ? FillUniformAir(coordinates, null, default, carry) : null;
        }
        if (section.Coordinates != coordinates) {
            throw new ArgumentException("分段坐标与流体传播目标不匹配。", nameof(section));
        }

        ReadOnlySpan<VoxelValue> cells = section.GetDenseCells(out VoxelValue uniform);
        if (cells.IsEmpty) {
            int blockId = uniform.BlockId;
            if (blockId == 0) {
                return writeCells ? FillUniformAir(coordinates, section, uniform, carry) : section;
            }
            carry.Fill(GetFluidId(blockId, fluidKinds));
            return section;
        }

        if (writeCells) {
            FillDenseSection(section, cells, fluidKinds, carry);
        }
        else {
            // 未请求的分段只需找每条竖列最靠下的非空气方块。
            for (int shaft = 0; shaft < carry.Length; shaft++) {
                int first = shaft * VoxelChunk.Size;
                int end = first + VoxelChunk.Size;
                for (int index = first; index < end; index++) {
                    int blockId = ReadBlockId(cells, index);
                    if (blockId != 0) {
                        carry[shaft] = GetFluidId(blockId, fluidKinds);
                        break;
                    }
                }
            }
        }
        return section;
    }

    static VoxelChunk FillUniformAir(Point3 coordinates, VoxelChunk section, VoxelValue air, ReadOnlySpan<int> carry) {
        int firstFluid = carry[0];
        if (carry.IndexOfAnyExcept(firstFluid) < 0) {
            if (firstFluid == 0) {
                return section;
            }
            VoxelValue fluid = new(firstFluid);
            if (section == null) {
                return new VoxelChunk(coordinates, fluid);
            }
            section.TryReplaceUniform(air, fluid);
            return section;
        }

        // 缺席分段直到确需写入流体时才分配。统一的空气保留原有的光照和状态，直到被流体填充。
        if (section == null) {
            VoxelValue[] cells = GC.AllocateUninitializedArray<VoxelValue>(VoxelChunk.CellCount);
            for (int shaft = 0; shaft < carry.Length; shaft++) {
                cells.AsSpan(shaft * VoxelChunk.Size, VoxelChunk.Size).Fill(new VoxelValue(carry[shaft]));
            }
            return VoxelChunk.FromDenseStorage(coordinates, cells);
        }
        for (int shaft = 0; shaft < carry.Length; shaft++) {
            if (carry[shaft] == 0) {
                continue;
            }
            VoxelValue fluid = new(carry[shaft]);
            int first = shaft * VoxelChunk.Size;
            int end = first + VoxelChunk.Size;
            for (int index = first; index < end; index++) {
                section.SetCell(index, fluid);
            }
        }
        return section;
    }

    static void FillDenseSection<TKind>(VoxelChunk section, ReadOnlySpan<VoxelValue> cells,
        ReadOnlySpan<TKind> fluidKinds, Span<int> carry) where TKind : class {
        for (int shaft = 0; shaft < carry.Length; shaft++) {
            int blockAbove = carry[shaft];
            int first = shaft * VoxelChunk.Size;
            for (int index = first + VoxelChunk.Size - 1; index >= first; index--) {
                int blockId = ReadBlockId(cells, index);
                if (blockId == 0 && blockAbove != 0 && GetFluidId(blockAbove, fluidKinds) != 0) {
                    section.SetCell(index, new VoxelValue(blockAbove));
                }
                else {
                    blockAbove = blockId;
                }
            }
            carry[shaft] = GetFluidId(blockAbove, fluidKinds);
        }
    }

    static int ReadBlockId(ReadOnlySpan<VoxelValue> cells, int index) =>
        (int)(VoxelChunk.ReadPackedCell(in cells[index]) & VoxelValue.MaximumBlockId);

    static int GetFluidId<TKind>(int blockId, ReadOnlySpan<TKind> fluidKinds) where TKind : class =>
        blockId < fluidKinds.Length && fluidKinds[blockId] != null ? blockId : 0;
}
