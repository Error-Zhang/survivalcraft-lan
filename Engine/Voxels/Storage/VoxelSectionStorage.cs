#nullable enable

namespace Engine.Voxels.Storage;

public sealed class VoxelSectionStorage(IRegionFileSystem files, int maxOpenFiles = 100) : IDisposable {
    const int ShaftCount = VoxelChunk.Size * VoxelChunk.Size;

    readonly RegionFileStorage m_regions = new(files, maxOpenFiles);
    readonly byte[] m_buffer = new byte[VoxelChunkCodec.MaximumEncodedSize];
    readonly Lock m_lock = new();

    // 查询区域目录项。明确保存的空气也有记录，具体内容由载入阶段验证。
    public bool HasSectionRecord(Point3 coordinates) => m_regions.HasRecord(coordinates);

    // 返回 true 且分段为空表示已保存全空气。返回 false 表示该坐标尚无存档。
    public bool TryLoad(Point3 coordinates, out VoxelChunk? section) {
        lock (m_lock) {
            int size = m_regions.Load(coordinates, m_buffer);
            if (size < 0) {
                section = null;
                return false;
            }
            int consumed = VoxelChunkCodec.Read(m_buffer.AsSpan(0, size), coordinates, out VoxelChunk decodedSection);
            ValidateRecordLength(coordinates, consumed, size);
            section = decodedSection;
            return true;
        }
    }

    // 验证后直接暂存压缩记录。缺失记录保留槽位，已保存的空气占用槽位。
    public bool TryLoadIntoArchive(Point3 coordinates, VoxelSectionArchive archive) {
        ArgumentNullException.ThrowIfNull(archive);
        lock (m_lock) {
            int size = m_regions.Load(coordinates, m_buffer);
            if (size < 0) {
                return false;
            }
            archive.ParkStored(coordinates, m_buffer.AsSpan(0, size));
            return true;
        }
    }

    // 按 Z、X 顺序写入竖列顶高。0 表示空气，其它值为分段内 Y 加一。
    // 缺少记录时返回 false，读取失败时保留调用方缓冲区的原值。
    public bool TryCopyTopmostBlockOffsets(Point3 coordinates, Span<byte> destination) {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, ShaftCount, nameof(destination));
        lock (m_lock) {
            int size = m_regions.Load(coordinates, m_buffer);
            if (size < 0) {
                return false;
            }

            Span<byte> offsets = stackalloc byte[ShaftCount];
            int consumed = VoxelChunkCodec.CopyTopmostBlockOffsets(m_buffer.AsSpan(0, size), offsets);
            ValidateRecordLength(coordinates, consumed, size);
            offsets.CopyTo(destination);
            return true;
        }
    }

    public void Save(Point3 coordinates, VoxelChunk? section) {
        if (section != null && section.Coordinates != coordinates) {
            throw new ArgumentException("Voxel section coordinates do not match the destination.", nameof(section));
        }
        lock (m_lock) {
            int size = VoxelChunkCodec.Write(m_buffer, section);
            m_regions.Save(coordinates, m_buffer.AsSpan(0, size));
        }
    }

    public int LoadColumnMetadata(Point2 column, Span<byte> destination) => m_regions.Load(column, destination);

    public void SaveColumnMetadata(Point2 column, ReadOnlySpan<byte> metadata) => m_regions.Save(column, metadata);

    static void ValidateRecordLength(Point3 coordinates, int consumed, int size) {
        if (consumed != size) {
            throw new InvalidDataException($"Trailing voxel section data at {coordinates}.");
        }
    }

    public void Dispose() {
        lock (m_lock) {
            m_regions.Dispose();
        }
    }
}
