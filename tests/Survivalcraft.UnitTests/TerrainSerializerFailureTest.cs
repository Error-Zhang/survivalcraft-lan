using Engine;
using Engine.Voxels;
using Game;
using System.Buffers.Binary;
using System.Text;
using Xunit;

namespace Survivalcraft.UnitTests;

public class TerrainSerializerFailureTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-terrain-load-");

    [Fact]
    public void MissingRecordReturnsFalse() {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        Assert.False(serializer.LoadChunkData(chunk));

        WriteRegionDirectoryEntry(0, 0);
        Assert.False(serializer.LoadChunkData(chunk));
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 1)]
    public void InvalidRegionDirectoryEntryIsNotMissing(int offset, int size) {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        WriteRegionDirectoryEntry(offset, size);

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(5, 0)]
    [InlineData(6, 4)]
    public void InvalidRleRecordIsNotLoaded(int recordLength, int highByte) {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        serializer.SaveColumnMetadata(chunk);
        serializer.SaveSection(Point3.Zero, new VoxelChunk(Point3.Zero, new VoxelValue(4095)));
        byte[] payload = new byte[1 + recordLength];
        payload[0] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(1), (uint)Terrain.MakeBlockValue(1, 15, 0));
        if (recordLength >= 5) {
            payload[5] = (byte)highByte;
        }
        WriteRegionDirectoryEntry(2052, payload.Length, name: "Region 0,1,0.dat", payload: payload);

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
        Assert.Equal(0L, chunk.GetCellValueFast(0));
    }

    [Fact]
    public void StorageIoFailurePropagates() {
        IOException failure = new("Read failure");
        using TerrainStore serializer = new(new TestFiles(failure));
        using TerrainColumn chunk = new(null, 0, 0);

        Assert.Same(failure, Assert.Throws<IOException>(() => serializer.LoadChunkData(chunk)));
    }

    [Fact]
    public void SaveFailureKeepsTheChunkDirty() {
        using TerrainStore serializer = new(new TestFiles());
        using TerrainColumn chunk = new(null, 0, 0) { State = TerrainColumnState.Valid, ModificationCounter = 1 };

        Assert.Throws<NotSupportedException>(() => serializer.SaveChunk(chunk));
        Assert.Equal(1, chunk.ModificationCounter);
    }

    [Fact]
    public void ResidentSaveFailureKeepsTheSectionDirty() {
        using TerrainStore serializer = new(new TestFiles());
        using TerrainColumn chunk = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = 2,
            DirtySectionMask = 2
        };
        Assert.Throws<NotSupportedException>(() => serializer.SaveChunk(chunk));
        Assert.Equal(2u, chunk.DirtySectionMask);
    }

    [Fact]
    public void OldRegionFormatIsRejectedBeforeReadingDirectoryEntries() {
        using TerrainStore serializer = new(m_directory.FullName);
        using TerrainColumn chunk = new(null, 0, 0);
        WriteRegionDirectoryEntry(0, 0, "RGN1");

        Assert.Throws<InvalidDataException>(() => serializer.LoadChunkData(chunk));
    }

    void WriteRegionDirectoryEntry(int offset, int size, string magic = "RGN2", string name = "Region 0,0.dat",
        byte[]? payload = null) {
        using Stream stream = File.Create(Path.Combine(m_directory.FullName, "Regions3D", name));
        using BinaryWriter writer = new(stream);
        writer.Write(Encoding.ASCII.GetBytes(magic));
        writer.Write(offset);
        writer.Write(size);
        stream.SetLength(sizeof(uint) + TerrainColumn.Size * TerrainColumn.Size * 2 * sizeof(int));
        if (payload != null) {
            stream.Position = offset;
            writer.Write("CHK3"u8);
            writer.Write(payload);
        }
    }

    public void Dispose() => m_directory.Delete(recursive: true);

    sealed class TestFiles(IOException? failure = null) : IRegionFileSystem {
        public Stream? OpenExisting(string name) => failure == null ? null : throw failure;
        public Stream Create(string name) => throw new NotSupportedException();
        public IEnumerable<string> ListFiles() => [];
        public bool Exists(string name) => false;
        public void Delete(string name) { }
        public void Move(string sourceName, string destinationName) => throw new NotSupportedException();
    }
}
