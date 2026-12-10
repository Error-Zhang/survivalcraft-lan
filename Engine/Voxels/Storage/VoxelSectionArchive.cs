using System.Buffers.Binary;

namespace Engine.Voxels.Storage;

// 同一列中暂不驻留的区块以压缩形式保留，写入方负责串行化槽位操作。
public sealed class VoxelSectionArchive(Point2 column, int firstSectionY, int sectionCount) {
    const byte IncludesLight = 1;
    const byte HasIndex = 2;
    const int CellsPerIndexEntry = 128;
    const int IndexEntryBytes = 2 * sizeof(ushort);
    const int IndexBytes = (VoxelChunk.CellCount / CellsPerIndexEntry) * IndexEntryBytes;
    const int MinimumIndexedLength = 4 * IndexBytes;

    readonly byte[][] m_sections = new byte[sectionCount][];

    public void Park(int sectionY, VoxelChunk section, Span<byte> scratch) {
        if (section != null && section.Coordinates != new Point3(column.X, sectionY, column.Y)) {
            throw new ArgumentException("停放区块的坐标与槽位不匹配。", nameof(section));
        }
        int length = VoxelChunkCodec.Write(scratch, section, includeLight: true);
        byte[] record = length == 1 ? [] : CreateRecord(scratch[..length], includeLight: true);
        Volatile.Write(ref m_sections[GetSlotIndex(sectionY)], record);
    }

    public void ParkUniform(int sectionY, VoxelValue value) {
        int slot = GetSlotIndex(sectionY);
        if (value == default) {
            Volatile.Write(ref m_sections[slot], []);
            return;
        }

        Span<byte> scratch = stackalloc byte[2 + VoxelRunCodec.RecordSize];
        int length = VoxelChunkCodec.WriteUniform(scratch, value.Packed, includeLight: true);
        Volatile.Write(ref m_sections[slot], CreateRecord(scratch[..length], includeLight: true));
    }

    internal void ParkStored(Point3 coordinates, ReadOnlySpan<byte> encoded) {
        if (coordinates.X != column.X || coordinates.Z != column.Y) {
            throw new ArgumentException("存档区块坐标与暂存列不匹配。", nameof(coordinates));
        }

        int slot = GetSlotIndex(coordinates.Y);
        byte[] record = CreateRecord(encoded, includeLight: false);
        Volatile.Write(ref m_sections[slot], record);
    }

    public bool TryRestore(int sectionY, out VoxelChunk section) {
        byte[] record = Volatile.Read(ref m_sections[sectionY - firstSectionY]);
        section = null;
        if (record == null) {
            return false;
        }
        if (record.Length != 0) {
            ReadOnlySpan<byte> encoded = GetEncoded(record);
            VoxelChunkCodec.Read(encoded, new Point3(column.X, sectionY, column.Y), out section, (record[0] & IncludesLight) != 0);
        }
        return true;
    }

    public void Release(int sectionY) => Volatile.Write(ref m_sections[sectionY - firstSectionY], null);

    public VoxelValue ReadCell(int sectionY, int cellIndex) {
        byte[] record = Volatile.Read(ref m_sections[sectionY - firstSectionY]);
        if (record is not { Length: > 0 }) {
            return default;
        }
        bool includeLight = (record[0] & IncludesLight) != 0;
        ReadOnlySpan<byte> encoded = GetEncoded(record);
        if ((record[0] & HasIndex) == 0) {
            return VoxelChunkCodec.ReadCell(encoded, cellIndex, includeLight);
        }

        VoxelChunk.CheckIndex(cellIndex);
        ReadOnlySpan<byte> encodedRuns = GetIndexedRuns(encoded, record.AsSpan(^IndexBytes), cellIndex, out int relativeCellIndex);
        return VoxelChunkCodec.ReadCellFromRuns(encodedRuns, relativeCellIndex, includeLight);
    }

    // 未停放返回 false。已停放的全空气列返回 true，且 localY 为 -1。
    public bool TryFindTopmostBlock(int sectionY, int localX, int localZ, out int localY) {
        int slot = GetSlotIndex(sectionY);
        int columnStart = GetShaftStart(localX, localZ);

        byte[] record = Volatile.Read(ref m_sections[slot]);
        localY = -1;
        if (record == null) {
            return false;
        }
        if (record.Length == 0) {
            return true;
        }

        bool includeLight = (record[0] & IncludesLight) != 0;
        ReadOnlySpan<byte> encoded = GetEncoded(record);
        if ((record[0] & HasIndex) != 0) {
            ReadOnlySpan<byte> encodedRuns = GetIndexedRuns(encoded, record.AsSpan(^IndexBytes), columnStart, out int relativeColumnStart);
            localY = VoxelChunkCodec.FindTopmostBlockFromRuns(encodedRuns, relativeColumnStart, includeLight);
        }
        else {
            localY = VoxelChunkCodec.FindTopmostBlock(encoded, columnStart, includeLight);
        }
        return true;
    }

    // 按 Y 递增写入一条竖列。未停放时保留缓冲区，已停放的全部空气写入默认值。
    public bool TryCopyShaft(int sectionY, int localX, int localZ, Span<VoxelValue> cells) {
        int slot = GetSlotIndex(sectionY);
        int columnStart = GetShaftStart(localX, localZ);
        ArgumentOutOfRangeException.ThrowIfLessThan(cells.Length, VoxelChunk.Size, nameof(cells));
        byte[] record = Volatile.Read(ref m_sections[slot]);
        if (record == null) {
            return false;
        }

        cells = cells[..VoxelChunk.Size];
        if (record.Length == 0) {
            cells.Clear();
        }
        else {
            bool includeLight = (record[0] & IncludesLight) != 0;
            ReadOnlySpan<byte> encoded = GetEncoded(record);
            if ((record[0] & HasIndex) != 0) {
                ReadOnlySpan<byte> encodedRuns = GetIndexedRuns(encoded, record.AsSpan(^IndexBytes), columnStart, out int relativeColumnStart);
                VoxelChunkCodec.CopyCellsFromRuns(encodedRuns, relativeColumnStart, cells, includeLight);
            }
            else {
                VoxelChunkCodec.CopyCells(encoded, columnStart, cells, includeLight);
            }
        }
        return true;
    }

    // 只有明确停放的全空气或同质分段返回 true。
    public bool TryGetUniformValue(int sectionY, out VoxelValue value) {
        byte[] record = Volatile.Read(ref m_sections[GetSlotIndex(sectionY)]);
        value = default;
        return record != null
            && (record.Length == 0 || (record[0] & HasIndex) == 0
                && VoxelChunkCodec.TryReadUniformValue(GetEncoded(record), out value, (record[0] & IncludesLight) != 0));
    }

    int GetSlotIndex(int sectionY) {
        long slot = (long)sectionY - firstSectionY;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((ulong)slot), (ulong)m_sections.Length, nameof(sectionY));
        return (int)slot;
    }

    static int GetShaftStart(int localX, int localZ) {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localX), (uint)VoxelChunk.Size, nameof(localX));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localZ), (uint)VoxelChunk.Size, nameof(localZ));
        return (localZ * VoxelChunk.Size + localX) * VoxelChunk.Size;
    }

    static ReadOnlySpan<byte> GetEncoded(byte[] record) =>
        (record[0] & HasIndex) == 0 ? record.AsSpan(1) : record.AsSpan(1, record.Length - 1 - IndexBytes);

    static ReadOnlySpan<byte> GetIndexedRuns(ReadOnlySpan<byte> encoded, ReadOnlySpan<byte> index, int cellIndex, out int relativeCellIndex) {
        ReadOnlySpan<byte> entry = index[((cellIndex / CellsPerIndexEntry) * IndexEntryBytes)..];
        int runOffset = BinaryPrimitives.ReadUInt16LittleEndian(entry);
        int cellsBeforeIndex = BinaryPrimitives.ReadUInt16LittleEndian(entry[sizeof(ushort)..]);
        relativeCellIndex = cellIndex % CellsPerIndexEntry + cellsBeforeIndex;
        return encoded[runOffset..];
    }

    static byte[] CreateRecord(ReadOnlySpan<byte> encoded, bool includeLight) {
        if (!includeLight && VoxelChunkCodec.TryReadUniformValue(encoded, out VoxelValue uniform, out int consumed, includeLight: false)) {
            ValidateLength(encoded, consumed);
            return uniform == default ? [] : CopyRecord(encoded, includeLight, default);
        }

        bool indexed = encoded.Length >= MinimumIndexedLength;
        if (!indexed && includeLight) {
            return CopyRecord(encoded, includeLight, default);
        }

        Span<byte> index = stackalloc byte[IndexBytes];
        Span<byte> remainingIndex = indexed ? index : default;
        int offset = 1;
        int runStart = 0;
        int nextIndexedCell = 0;
        bool allSame = !includeLight;
        VoxelValue first = default;
        while (runStart < VoxelChunk.CellCount) {
            int runOffset = offset;
            offset += VoxelRunCodec.Read(encoded[runOffset..], out VoxelValue value, out int count, includeLight);
            int runEnd = runStart + count;
            VoxelChunkCodec.ValidateRunEnd(runEnd);
            if (allSame) {
                if (runStart == 0) {
                    first = value;
                }
                else {
                    allSame = first == value;
                }
            }

            // 每 128 格记录其游程的字节偏移及格偏移。使用同一次扫描校验游程。
            while (indexed && nextIndexedCell < runEnd) {
                BinaryPrimitives.WriteUInt16LittleEndian(remainingIndex, (ushort)runOffset);
                BinaryPrimitives.WriteUInt16LittleEndian(remainingIndex[sizeof(ushort)..], (ushort)(nextIndexedCell - runStart));
                remainingIndex = remainingIndex[IndexEntryBytes..];
                nextIndexedCell += CellsPerIndexEntry;
            }
            runStart = runEnd;
        }
        ValidateLength(encoded, offset);

        // 解码后原本会折叠的同质游程，也按同质记录暂存。
        if (allSame) {
            if (first == default) {
                return [];
            }
            Span<byte> compact = stackalloc byte[1 + VoxelRunCodec.RecordSize];
            int size = VoxelChunkCodec.WriteUniform(compact, first.Packed, includeLight: false);
            return CopyRecord(compact[..size], includeLight, default);
        }

        return CopyRecord(encoded, includeLight, indexed ? index : default);
    }

    static byte[] CopyRecord(ReadOnlySpan<byte> encoded, bool includeLight, ReadOnlySpan<byte> index) {
        byte[] record = GC.AllocateUninitializedArray<byte>(1 + encoded.Length + index.Length);
        record[0] = (byte)((includeLight ? IncludesLight : 0) | (index.IsEmpty ? 0 : HasIndex));
        encoded.CopyTo(record.AsSpan(1));
        index.CopyTo(record.AsSpan(1 + encoded.Length));
        return record;
    }

    static void ValidateLength(ReadOnlySpan<byte> encoded, int consumed) {
        if (consumed != encoded.Length) {
            throw new InvalidDataException("暂存区块记录末尾有多余数据。");
        }
    }
}
