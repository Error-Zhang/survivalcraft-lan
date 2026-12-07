using System.Buffers.Binary;

namespace Engine.Voxels;

// 同一列中暂不驻留的区块以压缩形式保留，写入方负责串行化槽位操作。
public sealed class VoxelSectionArchive(Point2 column, int firstSectionY, int sectionCount) {
    const byte IndexedRecord = byte.MaxValue;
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
        byte[] record = length == 1 ? [] : CreateRecord(scratch[..length]);
        Volatile.Write(ref m_sections[sectionY - firstSectionY], record);
    }

    public bool TryRestore(int sectionY, out VoxelChunk section) {
        byte[] record = Volatile.Read(ref m_sections[sectionY - firstSectionY]);
        section = null;
        if (record == null) {
            return false;
        }
        if (record.Length != 0) {
            ReadOnlySpan<byte> encoded = record[0] == IndexedRecord ? record.AsSpan(1, record.Length - 1 - IndexBytes) : record;
            VoxelChunkCodec.Read(encoded, new Point3(column.X, sectionY, column.Y), out section, includeLight: true);
        }
        return true;
    }

    public void Release(int sectionY) => Volatile.Write(ref m_sections[sectionY - firstSectionY], null);

    public VoxelValue ReadCell(int sectionY, int cellIndex) {
        byte[] record = Volatile.Read(ref m_sections[sectionY - firstSectionY]);
        if (record is not { Length: > 0 }) {
            return default;
        }
        if (record[0] != IndexedRecord) {
            return VoxelChunkCodec.ReadCell(record, cellIndex, includeLight: true);
        }

        VoxelChunk.CheckIndex(cellIndex);
        ReadOnlySpan<byte> encodedRuns = GetIndexedRuns(record, cellIndex, out int relativeCellIndex);
        return VoxelChunkCodec.ReadCellFromRuns(encodedRuns, relativeCellIndex, includeLight: true);
    }

    // 未停放返回 false。已停放的全空气列返回 true，且 localY 为 -1。
    public bool TryFindTopmostBlock(int sectionY, int localX, int localZ, out int localY) {
        long slot = (long)sectionY - firstSectionY;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((ulong)slot), (ulong)m_sections.Length, nameof(sectionY));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localX), (uint)VoxelChunk.Size, nameof(localX));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(unchecked((uint)localZ), (uint)VoxelChunk.Size, nameof(localZ));

        byte[] record = Volatile.Read(ref m_sections[(int)slot]);
        localY = -1;
        if (record == null) {
            return false;
        }
        if (record.Length == 0) {
            return true;
        }

        int columnStart = (localZ * VoxelChunk.Size + localX) * VoxelChunk.Size;
        if (record[0] == IndexedRecord) {
            ReadOnlySpan<byte> encodedRuns = GetIndexedRuns(record, columnStart, out int relativeColumnStart);
            localY = VoxelChunkCodec.FindTopmostBlockFromRuns(encodedRuns, relativeColumnStart, includeLight: true);
        }
        else {
            localY = VoxelChunkCodec.FindTopmostBlock(record, columnStart, includeLight: true);
        }
        return true;
    }

    static ReadOnlySpan<byte> GetIndexedRuns(byte[] record, int cellIndex, out int relativeCellIndex) {
        int indexStart = record.Length - IndexBytes;
        int entryOffset = indexStart + (cellIndex / CellsPerIndexEntry) * IndexEntryBytes;
        int runOffset = BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(entryOffset));
        int cellsBeforeIndex = BinaryPrimitives.ReadUInt16LittleEndian(record.AsSpan(entryOffset + sizeof(ushort)));
        relativeCellIndex = cellIndex % CellsPerIndexEntry + cellsBeforeIndex;
        return record.AsSpan(1 + runOffset, indexStart - 1 - runOffset);
    }

    static byte[] CreateRecord(ReadOnlySpan<byte> encoded) {
        if (encoded.Length < MinimumIndexedLength) {
            return encoded.ToArray();
        }

        // 内存索引保存每 128 格所在游程的字节偏移及该游程内的格偏移。
        byte[] record = GC.AllocateUninitializedArray<byte>(1 + encoded.Length + IndexBytes);
        record[0] = IndexedRecord;
        encoded.CopyTo(record.AsSpan(1));
        Span<byte> index = record.AsSpan(1 + encoded.Length);
        int runOffset = 1;
        int nextRunOffset = 1;
        int runStart = 0;
        int runEnd = 0;
        for (int cellIndex = 0; cellIndex < VoxelChunk.CellCount; cellIndex += CellsPerIndexEntry) {
            while (cellIndex >= runEnd) {
                runOffset = nextRunOffset;
                runStart = runEnd;
                nextRunOffset += VoxelRunCodec.Read(encoded[runOffset..], out _, out int count, includeLight: true);
                runEnd += count;
            }
            BinaryPrimitives.WriteUInt16LittleEndian(index, (ushort)runOffset);
            BinaryPrimitives.WriteUInt16LittleEndian(index[sizeof(ushort)..], (ushort)(cellIndex - runStart));
            index = index[IndexEntryBytes..];
        }
        return record;
    }
}
