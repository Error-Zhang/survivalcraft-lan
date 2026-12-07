using System.Buffers;
using Engine;
using Engine.Voxels;

namespace Game.Network;

public sealed record TerrainSectionSnapshot(VoxelChunk Voxels, ReadOnlyMemory<int> Shafts);

public sealed class TerrainSyncSectionListPacket : TerrainPacketBase {
    public const int MaximumSections = 8;
    public const int ShaftCount = VoxelChunk.Size * VoxelChunk.Size;

    public override byte ID => (byte)PacketType.TerrainSyncSectionList;
    public override NetworkState MinNeedState => NetworkState.ProjectLoaded;
    public IReadOnlyList<TerrainSectionSnapshot> Sections { get; private set; } = [];

    public TerrainSyncSectionListPacket() { }

    public TerrainSyncSectionListPacket(IReadOnlyList<TerrainSectionSnapshot> sections) {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sections.Count, MaximumSections);
        Sections = sections;
    }

    public override void Serialize(PacketSerializer archive) {
        byte count = (byte)Sections.Count;
        archive.Value(ref count);
        if (count > MaximumSections) {
            throw new InvalidDataException($"地形分段数量无效：{count}。");
        }

        byte[] rented = ArrayPool<byte>.Shared.Rent(VoxelChunkCodec.MaximumEncodedSizeWithLight);
        Span<byte> buffer = rented.AsSpan(0, VoxelChunkCodec.MaximumEncodedSizeWithLight);
        try {
            if (archive.IsWriting) {
                foreach (TerrainSectionSnapshot snapshot in Sections) {
                    WriteSection(archive, snapshot, buffer);
                }
            }
            else {
                TerrainSectionSnapshot[] sections = new TerrainSectionSnapshot[count];
                for (int i = 0; i < sections.Length; i++) {
                    sections[i] = ReadSection(archive, buffer);
                }
                Sections = sections;
            }
        }
        finally {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static void WriteSection(PacketSerializer archive, TerrainSectionSnapshot snapshot, Span<byte> buffer) {
        Point3 coordinates = snapshot.Voxels.Coordinates;
        archive.Value(ref coordinates);
        ushort length = checked((ushort)VoxelChunkCodec.Write(buffer, snapshot.Voxels, includeLight: true));
        archive.Value(ref length);
        archive.Raw(buffer[..length]);
        if (snapshot.Shafts.Length != ShaftCount) {
            throw new InvalidDataException("地形分段缺少列元数据。");
        }
        foreach (int shaft in snapshot.Shafts.Span) {
            int value = shaft;
            archive.Value(ref value);
        }
    }

    private static TerrainSectionSnapshot ReadSection(PacketSerializer archive, Span<byte> buffer) {
        Point3 coordinates = default;
        ushort length = 0;
        archive.Value(ref coordinates);
        archive.Value(ref length);
        if (length == 0 || length > buffer.Length) {
            throw new InvalidDataException($"地形分段编码长度无效：{length}。");
        }
        Span<byte> encoded = buffer[..length];
        archive.Raw(encoded);
        int consumed = VoxelChunkCodec.Read(encoded, coordinates, out VoxelChunk voxels, includeLight: true);
        if (consumed != length) {
            throw new InvalidDataException("地形分段包含未解析的数据。");
        }
        int[] shafts = new int[ShaftCount];
        for (int i = 0; i < shafts.Length; i++) {
            archive.Value(ref shafts[i]);
        }
        // 编码内的空标记表示服务端确认这里全是空气。
        return new TerrainSectionSnapshot(voxels ?? new VoxelChunk(coordinates), shafts);
    }

    public override void Handle(bool isServer) {
        if (isServer) {
            return;
        }
        TerrainUpdater updater = GameManager.Project?.FindSubsystem<SubsystemTerrain>()?.TerrainUpdater;
        if (updater == null) {
            return;
        }
        foreach (TerrainSectionSnapshot snapshot in Sections) {
            updater.TryApplyNetworkSection(snapshot.Voxels, snapshot.Shafts.Span);
        }
    }
}
