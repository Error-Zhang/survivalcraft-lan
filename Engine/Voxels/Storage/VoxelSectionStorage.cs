#nullable enable

namespace Engine.Voxels;

public sealed class VoxelSectionStorage(IRegionFileSystem files, int maxOpenFiles = 100) : IDisposable {
    readonly RegionFileStorage m_regions = new(files, maxOpenFiles);
    readonly byte[] m_buffer = new byte[VoxelChunkCodec.MaximumEncodedSize];
    readonly Lock m_lock = new();

    // 返回 true 且分段为空表示已保存全空气。返回 false 表示该坐标尚无存档。
    public bool TryLoad(Point3 coordinates, out VoxelChunk? section) {
        lock (m_lock) {
            int size = m_regions.Load(coordinates, m_buffer);
            if (size < 0) {
                section = null;
                return false;
            }
            int consumed = VoxelChunkCodec.Read(m_buffer.AsSpan(0, size), coordinates, out VoxelChunk decodedSection);
            if (consumed != size) {
                throw new InvalidDataException($"Trailing voxel section data at {coordinates}.");
            }
            section = decodedSection;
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

    public void Dispose() {
        lock (m_lock) {
            m_regions.Dispose();
        }
    }
}
