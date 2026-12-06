using System.Buffers.Binary;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class TerrainSerializerCodecTest : IDisposable {
    readonly DirectoryInfo m_directory = Directory.CreateTempSubdirectory("scdev-terrain-codec-");

    [Fact]
    public void RegionRoundTripPreservesHighBlockAndDataBitsAndShaftClimate() {
        const int chunkX = -17;
        const int chunkZ = 32;
        long value = Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);
        int shaft = Terrain.ReplaceTemperature(Terrain.ReplaceHumidity(0, 9), 12);
        using (TerrainStore serializer = new(m_directory.FullName))
        using (TerrainColumn chunk = new(null, chunkX, chunkZ) { State = TerrainColumnState.Valid, ModificationCounter = 1 }) {
            chunk.SetCellValueFast(0, 0, 0, value);
            chunk.SetCellValueFast(7, 15, 11, value);
            chunk.SetCellValueFast(7, 16, 11, value);
            chunk.SetCellValueFast(TerrainColumn.CellCount - 1, value);
            chunk.SetShaftValueFast(7, 11, shaft);

            serializer.SaveChunk(chunk);
            Assert.Equal(0, chunk.ModificationCounter);
        }

        using TerrainStore reader = new(m_directory.FullName);
        using TerrainColumn restored = new(null, chunkX, chunkZ);
        Assert.True(reader.LoadChunkData(restored));
        long expected = Terrain.ReplaceLight(value, 0);
        Assert.Equal(expected, restored.GetCellValueFast(0, 0, 0));
        Assert.Equal(expected, restored.GetCellValueFast(7, 15, 11));
        Assert.Equal(expected, restored.GetCellValueFast(7, 16, 11));
        Assert.Equal(expected, restored.GetCellValueFast(TerrainColumn.CellCount - 1));
        Assert.Equal(0L, restored.GetCellValueFast(11, 16, 7));
        Assert.Equal(shaft, restored.GetShaftValueFast(7, 11));
    }

    [Fact]
    public void ColumnMetadataSavesEveryShaftAsLittleEndianInt32() {
        using TerrainColumn source = new(null, 0, 0);
        using (TerrainStore writer = new(m_directory.FullName)) {
            for (int z = 0; z < TerrainColumn.Size; z++) {
                for (int x = 0; x < TerrainColumn.Size; x++) {
                    int shaft = unchecked((int)(0xAB853F00u + (uint)(x + z * TerrainColumn.Size)));
                    source.SetShaftValueFast(x, z, shaft);
                }
            }
            writer.SaveColumnMetadata(source);
        }

        byte[] file = File.ReadAllBytes(Path.Combine(m_directory.FullName, "Regions3D", "Region 0,0.dat"));
        int offset = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(4));
        Assert.Equal(1024, BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(8)));
        Assert.True(file.AsSpan(offset + 4, 4).SequenceEqual(new byte[] { 0x00, 0x3F, 0x85, 0xAB }));

        using TerrainStore reader = new(m_directory.FullName);
        using TerrainColumn restored = new(null, 0, 0);
        Assert.True(reader.TryLoadColumnMetadata(restored));
        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                Assert.Equal(source.GetShaftValueFast(x, z), restored.GetShaftValueFast(x, z));
            }
        }
    }

    [Fact]
    public void SavingResidentChangesPreservesSectionsOutsideTheRequestedMask() {
        const int residentY = 2;
        const int savedY = 5;
        uint resident = 1u << residentY;
        uint unrequested = 1u << savedY;
        Point3 residentCoordinates = new(0, residentY, 0);
        Point3 savedCoordinates = new(0, savedY, 0);
        VoxelValue oldValue = new(1024);
        VoxelValue newValue = new(4095);
        using TerrainStore serializer = new(m_directory.FullName);
        serializer.SaveSection(savedCoordinates, new VoxelChunk(savedCoordinates, oldValue));
        using TerrainColumn chunk = new(null, 0, 0) {
            UsesLocalSectionStreaming = true,
            ResidentSectionMask = resident
        };
        chunk.SetCellValueFast(0, residentY * VoxelChunk.Size, 0, (long)newValue.Packed);
        chunk.DirtySectionMask = resident | unrequested;

        serializer.SaveChunk(chunk);

        Assert.Equal(unrequested, chunk.DirtySectionMask);
        Assert.True(serializer.TryLoadSection(residentCoordinates, out VoxelChunk updated));
        Assert.Equal(newValue, updated.GetCell(0));
        Assert.True(serializer.TryLoadSection(savedCoordinates, out VoxelChunk preserved));
        Assert.Equal(oldValue, preserved.GetCell(0));
    }

    public void Dispose() => m_directory.Delete(recursive: true);
}
