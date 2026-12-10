using System.Runtime.CompilerServices;

namespace Engine.Voxels.Chunks {
    public sealed class VoxelChunk {
        public const int SizeBits = 4;
        public const int Size = 1 << SizeBits;
        public const int CellCount = Size * Size * Size;
        public const int MinimumChunkCoordinate = int.MinValue >> SizeBits;
        public const int MaximumChunkCoordinate = int.MaxValue >> SizeBits;

        sealed class UniformCells(VoxelValue value) {
            public readonly VoxelValue Value = value;
        }

        static readonly UniformCells s_empty = new(default);
        object m_storage;

        public VoxelChunk(Point3 coordinates, VoxelValue uniformValue = default) {
            Coordinates = coordinates;
            m_storage = CreateUniformStorage(uniformValue);
        }

        public Point3 Coordinates { get; }

        // 调用方在复制期间须停止写入。
        public VoxelChunk CreateSnapshot() {
            object storage = Volatile.Read(ref m_storage);
            return storage is VoxelValue[] cells
                ? FromDenseStorage(Coordinates, (VoxelValue[])cells.Clone())
                : new VoxelChunk(Coordinates) { m_storage = storage };
        }

        internal static VoxelChunk FromDenseStorage(Point3 coordinates, VoxelValue[] cells) =>
            new(coordinates) { m_storage = cells };

        // 按 Z、X、Y 顺序填充调用方缓冲区。复制期间须停止写入。
        public void CopyCellsTo(Span<VoxelValue> destination) {
            ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, CellCount, nameof(destination));
            ReadOnlySpan<VoxelValue> cells = GetDenseCells(out VoxelValue uniformValue);
            if (cells.IsEmpty) {
                destination[..CellCount].Fill(uniformValue);
            }
            else {
                cells.CopyTo(destination);
            }
        }

        // 算术右移让负坐标也按向下取整映射到区块。
        public static Point3 GetChunkCoordinates(Point3 worldCell) =>
            new(worldCell.X >> SizeBits, worldCell.Y >> SizeBits, worldCell.Z >> SizeBits);

        public static Point3 GetLocalCoordinates(Point3 worldCell) =>
            new(worldCell.X & (Size - 1), worldCell.Y & (Size - 1), worldCell.Z & (Size - 1));

        public VoxelValue GetCell(int localX, int localY, int localZ) => GetCell(GetCellIndex(localX, localY, localZ));

        // 返回竖列内最高非空气方块的局部 Y。整列为空时返回 -1。
        public int FindTopmostBlock(int localX, int localZ) => FindTopmostBlockAtIndex(GetCellIndex(localX, 0, localZ));

        // 从下向上复制一条竖列。同质区段无需展开。
        public void CopyShaft(int localX, int localZ, Span<VoxelValue> cells) {
            int start = GetCellIndex(localX, 0, localZ);
            ArgumentOutOfRangeException.ThrowIfLessThan(cells.Length, Size, nameof(cells));
            ReadOnlySpan<VoxelValue> dense = GetDenseCells(out VoxelValue uniform);
            if (dense.IsEmpty) {
                cells[..Size].Fill(uniform);
            }
            else {
                dense.Slice(start, Size).CopyTo(cells);
            }
        }

        internal int FindTopmostBlockAtIndex(int columnStart, int maximumLocalY = Size - 1) {
            object storage = Volatile.Read(ref m_storage);
            if (storage is UniformCells uniform) {
                return uniform.Value.BlockId == 0 ? -1 : maximumLocalY;
            }

            return FindDenseTopmostBlock((VoxelValue[])storage, columnStart, maximumLocalY);
        }

        // 按 Z、X 顺序写入竖列顶高。0 表示空气，其它值为局部 Y 加一。
        // 每格原子读取。需要整段一致时调用方须停止写入。
        public void CopyTopmostBlockOffsets(Span<byte> destination) {
            const int shaftCount = Size * Size;
            ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, shaftCount, nameof(destination));
            destination = destination[..shaftCount];
            object storage = Volatile.Read(ref m_storage);
            if (storage is UniformCells uniform) {
                destination.Fill(uniform.Value.BlockId == 0 ? (byte)0 : (byte)Size);
                return;
            }

            VoxelValue[] cells = (VoxelValue[])storage;
            for (int shaft = 0; shaft < destination.Length; shaft++) {
                destination[shaft] = (byte)(FindDenseTopmostBlock(cells, shaft * Size, Size - 1) + 1);
            }
        }

        static int FindDenseTopmostBlock(VoxelValue[] cells, int columnStart, int maximumLocalY) {
            for (int localY = maximumLocalY; localY >= 0; localY--) {
                ref ulong packed = ref Unsafe.As<VoxelValue, ulong>(ref cells[columnStart + localY]);
                if ((Volatile.Read(ref packed) & VoxelValue.MaximumBlockId) != 0) {
                    return localY;
                }
            }
            return -1;
        }

        public void SetCell(int localX, int localY, int localZ, VoxelValue value) =>
            SetCell(GetCellIndex(localX, localY, localZ), value);

        public VoxelValue GetCell(int index) {
            object storage = Volatile.Read(ref m_storage);
            if (storage is VoxelValue[] cells) {
                // 使用底层 64 位字段进行原子读取，避免 32 位平台的并发读写撕裂。
                ref ulong packed = ref Unsafe.As<VoxelValue, ulong>(ref cells[index]);
                return Unsafe.BitCast<ulong, VoxelValue>(Volatile.Read(ref packed));
            }

            CheckIndex(index);
            return ((UniformCells)storage).Value;
        }

        public void SetCell(int index, VoxelValue value) {
            while (true) {
                object storage = Volatile.Read(ref m_storage);
                if (storage is VoxelValue[] cells) {
                    ref ulong packed = ref Unsafe.As<VoxelValue, ulong>(ref cells[index]);
                    Volatile.Write(ref packed, value.Packed);
                    return;
                }

                CheckIndex(index);
                VoxelValue uniformValue = ((UniformCells)storage).Value;
                if (uniformValue == value) {
                    return;
                }

                VoxelValue[] expanded = CreateDenseStorage(uniformValue);
                expanded[index] = value;
                if (ReferenceEquals(Interlocked.CompareExchange(ref m_storage, expanded, storage), storage)) {
                    return;
                }
            }
        }

        public bool TryGetUniformValue(out VoxelValue value) {
            if (Volatile.Read(ref m_storage) is UniformCells uniform) {
                value = uniform.Value;
                return true;
            }
            value = default;
            return false;
        }

        // 同质区块返回空跨度和统一值。稠密跨度借用区块缓冲区，读取期间须停止写入。
        public ReadOnlySpan<VoxelValue> GetDenseCells(out VoxelValue uniformValue) {
            object storage = Volatile.Read(ref m_storage);
            if (storage is UniformCells uniform) {
                uniformValue = uniform.Value;
                return default;
            }
            uniformValue = default;
            return (VoxelValue[])storage;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ulong ReadPackedCell(in VoxelValue value) {
            if (IntPtr.Size == sizeof(ulong)) {
                return value.Packed;
            }
            ref ulong packed = ref Unsafe.As<VoxelValue, ulong>(ref Unsafe.AsRef(in value));
            return Volatile.Read(ref packed);
        }

        public bool TryReplaceUniform(VoxelValue expected, VoxelValue replacement) {
            if (Volatile.Read(ref m_storage) is not UniformCells uniform || uniform.Value != expected) {
                return false;
            }

            return expected == replacement
                || ReferenceEquals(Interlocked.CompareExchange(ref m_storage, CreateUniformStorage(replacement), uniform), uniform);
        }

        // 压缩期间调用方须独占写入。并发读者可继续读取已发布的旧缓冲区。
        public bool TryCompactUniform(out VoxelValue value) {
            object storage = Volatile.Read(ref m_storage);
            if (storage is UniformCells uniform) {
                value = uniform.Value;
                return true;
            }

            VoxelValue[] cells = (VoxelValue[])storage;
            value = cells[0];
            for (int index = 1; index < cells.Length; index++) {
                if (cells[index] != value) {
                    value = default;
                    return false;
                }
            }

            Volatile.Write(ref m_storage, CreateUniformStorage(value));
            return true;
        }

        static UniformCells CreateUniformStorage(VoxelValue value) => value == default ? s_empty : new(value);

        static VoxelValue[] CreateDenseStorage(VoxelValue value) {
            VoxelValue[] cells = new VoxelValue[CellCount];
            if (value != default) {
                Array.Fill(cells, value);
            }
            return cells;
        }

        internal static void CheckIndex(int index) {
            if (unchecked((uint)index) >= CellCount) {
                throw new IndexOutOfRangeException();
            }
        }

        static int GetCellIndex(int localX, int localY, int localZ) {
            // 无符号比较同时拦截负数和超出区块尺寸的坐标。
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localX), (uint)Size, nameof(localX));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localY), (uint)Size, nameof(localY));
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localZ), (uint)Size, nameof(localZ));
            return (localZ * Size + localX) * Size + localY;
        }
    }
}
