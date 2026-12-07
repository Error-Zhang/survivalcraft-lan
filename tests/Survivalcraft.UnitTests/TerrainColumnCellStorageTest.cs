using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class TerrainColumnCellStorageTest {
    [Fact]
    public void ContentOnlyColumnsDoNotCreateRenderStateUntilMeshingRequestsIt() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(-2, 3);
        TerrainRenderer renderer = new() { m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain } };

        column.SetCellValueFast(3, 21, 1, 4095);
        column.InvalidateSectionGeometry(1);
        renderer.DisposeTerrainColumnGeometryVertexIndexBuffers(column);
        Assert.Null(column.Geometry);

        TerrainColumnGeometry mesh = column.GetOrCreateGeometry();
        Assert.Same(mesh, column.GetOrCreateGeometry());
        mesh.GeneratedContentsHashes[1] = 123;
        column.InvalidateSectionGeometry(1);
        Assert.Equal(0, mesh.GeneratedContentsHashes[1]);
        Assert.Equal(4095, column.GetCellContentsFast(3, 21, 1));

        terrain.FreeColumn(column);
        Assert.Null(column.Geometry);
        Assert.Throws<ObjectDisposedException>(() => column.GetOrCreateGeometry());
    }

    [Theory]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(int.MaxValue, int.MinValue)]
    [InlineData(16, -32)]
    public void ColumnBoundsCoverTheIntegerCellsWithoutOverflowing(int worldX, int worldZ) {
        int chunkX = worldX >> VoxelChunk.SizeBits;
        int chunkZ = worldZ >> VoxelChunk.SizeBits;
        using TerrainColumn column = new(null, chunkX, chunkZ);

        Assert.Equal(chunkX * VoxelChunk.Size, column.Origin.X);
        Assert.Equal(chunkZ * VoxelChunk.Size, column.Origin.Y);
        Assert.True(column.BoundingBox.Min.X <= (double)column.Origin.X);
        Assert.True(column.BoundingBox.Min.Z <= (double)column.Origin.Y);
        Assert.True(column.BoundingBox.Max.X >= (long)column.Origin.X + (double)VoxelChunk.Size);
        Assert.True(column.BoundingBox.Max.Z >= (long)column.Origin.Y + (double)VoxelChunk.Size);
    }

    [Fact]
    public void ColumnOriginsRejectChunkCoordinatesOutsideIntegerCellSpace() {
        Assert.Throws<ArgumentOutOfRangeException>("x", () => new TerrainColumn(null, VoxelChunk.MaximumChunkCoordinate + 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>("z", () => new TerrainColumn(null, 0, VoxelChunk.MinimumChunkCoordinate - 1));
    }

    [Fact]
    public void CoordinatesAndIndicesAddressTheSameCells() {
        using TerrainColumn chunk = new(null, -2, 3);
        const long highDataBit = 1L << 33;

        for (int z = 0; z < TerrainColumn.Size; z++) {
            for (int x = 0; x < TerrainColumn.Size; x++) {
                for (int y = 0; y < TerrainColumn.Height; y++) {
                    int index = TerrainColumn.CalculateCellIndex(x, y, z);
                    Assert.Equal(0, chunk.GetCellValueFast(index));
                    chunk.SetCellValueFast(x, y, z, highDataBit | (uint)index);
                }
            }
        }

        for (int index = 0; index < TerrainColumn.CellCount; index++) {
            Assert.Equal(highDataBit | (uint)index, chunk.GetCellValueFast(index));
        }

        Point3 position = new(15, 16, 15);
        long maximumValue = Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, VoxelValue.MaximumLight, VoxelValue.MaximumData);
        chunk.SetCellValueFast(position, maximumValue);
        Assert.Equal(maximumValue, chunk.GetCellValueFast(position));
        Assert.Equal(maximumValue, chunk.GetCellValueFast(15, 16, 15));
    }

    [Fact]
    public void TerrainLookupReturnsSeparateVoxelChunksForTheSameColumn() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(-2, -3);
        Point3 bottom = new(-17, 15, -33);
        Point3 above = new(-17, 16, -33);
        long bottomValue = Terrain.MakeBlockValue(284);
        long aboveValue = Terrain.MakeBlockValue(4095, 12, VoxelValue.MaximumData);

        Assert.Same(column, terrain.GetColumnAtCell(bottom.X, bottom.Z));
        Assert.Null(terrain.GetVoxelChunkAtCell(bottom));
        Assert.Null(terrain.GetVoxelChunkAtCell(above));

        terrain.SetCellValueFast(bottom, bottomValue);
        terrain.SetCellValueFast(above, aboveValue);
        VoxelChunk bottomChunk = terrain.GetVoxelChunkAtCell(bottom);
        VoxelChunk aboveChunk = terrain.GetVoxelChunkAtCoords(-2, 1, -3);

        Assert.Equal(new Point3(-2, 0, -3), bottomChunk.Coordinates);
        Assert.Equal(new Point3(-2, 1, -3), aboveChunk.Coordinates);
        Assert.NotSame(bottomChunk, aboveChunk);
        Assert.Same(bottomChunk, terrain.GetVoxelChunkAtCoords(bottomChunk.Coordinates));
        Assert.Same(aboveChunk, terrain.GetVoxelChunkAtCell(above.X, above.Y, above.Z));
        Assert.Equal((ulong)bottomValue, bottomChunk.GetCell(15, 15, 15).Packed);
        Assert.Equal((ulong)aboveValue, aboveChunk.GetCell(15, 0, 15).Packed);
        Assert.Equal(bottomValue, terrain.GetCellValueFast(bottom));
        Assert.Equal(aboveValue, terrain.GetCellValueFastChunkExists(above));
        Assert.Null(terrain.GetVoxelChunkAtCell(new Point3(bottom.X, -1, bottom.Z)));
        Assert.Null(terrain.GetVoxelChunkAtCell(above.X, TerrainColumn.Height, above.Z));
        Assert.Null(terrain.GetVoxelChunkAtCoords(-2, -1, -3));
        Assert.Null(terrain.GetVoxelChunkAtCoords(-2, TerrainColumn.SlicesCount, -3));
        Assert.Null(terrain.GetVoxelChunkAtCoords(-2, 2, -3));
        Assert.Null(terrain.GetVoxelChunkAtCoords(-1, 0, -3));

        terrain.FreeColumn(column);
        Assert.Null(terrain.GetVoxelChunkAtCell(bottom));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(TerrainColumn.CellCount)]
    public void InvalidIndicesDoNotWrapToAnotherSection(int index) {
        using TerrainColumn chunk = new(null, 0, 0);

        Assert.Throws<IndexOutOfRangeException>(() => chunk.GetCellValueFast(index));
        Assert.Throws<IndexOutOfRangeException>(() => chunk.SetCellValueFast(index, 0));
    }

    [Theory]
    [InlineData(1, -1, 0)]
    [InlineData(0, TerrainColumn.Height, 0)]
    [InlineData(-1, 0, 1)]
    [InlineData(TerrainColumn.Size, 0, 0)]
    [InlineData(0, 0, TerrainColumn.Size)]
    [InlineData(0, int.MinValue, 0)]
    [InlineData(1 << 24, 0, 0)]
    public void InvalidLocalCoordinatesCannotAliasAStoredCell(int x, int y, int z) {
        using TerrainColumn column = new(null, 0, 0);
        column.SetCellValueFast(0, 4095);

        Assert.Throws<IndexOutOfRangeException>(() => TerrainColumn.CalculateCellIndex(x, y, z));
        Assert.Throws<IndexOutOfRangeException>(() => column.GetCellValueFast(x, y, z));
        Assert.Throws<IndexOutOfRangeException>(() => column.SetCellValueFast(new Point3(x, y, z), 12));
        Assert.Equal(4095, column.GetCellValueFast(0));
    }

    [Fact]
    public void GeneratedSectionReplacesOnlyItsOwnCells() {
        using TerrainColumn chunk = new(null, -4, 2);
        chunk.SetCellValueFast(3, 15, 8, 1);
        chunk.SetCellValueFast(3, 16, 8, 2);
        chunk.SetCellValueFast(3, 17, 8, 3);
        VoxelChunk section = new(new Point3(-4, 1, 2));
        section.SetCell(3, 0, 8, new VoxelValue(VoxelValue.MaximumBlockId, 10, VoxelValue.MaximumData));

        chunk.WriteGeneratedSection(section);

        Assert.Equal(1, chunk.GetCellValueFast(3, 15, 8));
        Assert.Equal(Terrain.MakeBlockValue(VoxelValue.MaximumBlockId, 10, VoxelValue.MaximumData), chunk.GetCellValueFast(3, 16, 8));
        Assert.Equal(0, chunk.GetCellValueFast(3, 17, 8));
    }

    [Fact]
    public void InvalidGeneratedSectionsLeaveExistingCellsIntact() {
        using TerrainColumn chunk = new(null, 0, 0);
        chunk.SetCellValueFast(0, 1);
        Assert.Throws<ArgumentException>(() => chunk.WriteGeneratedSection(new VoxelChunk(new Point3(0, -1, 0))));
        Assert.Throws<ArgumentException>(() => chunk.WriteGeneratedSection(new VoxelChunk(new Point3(1, 0, 0))));
        Assert.Equal(1, chunk.GetCellValueFast(0));
    }

    [Fact]
    public void GeneratedSectionTransfersItsStorageToTheColumn() {
        using TerrainColumn chunk = new(null, 1, -3);
        VoxelChunk section = new(new Point3(1, 2, -3));
        section.SetCell(5, 3, 1, new VoxelValue(123));

        chunk.WriteGeneratedSection(section);

        Assert.Same(section, chunk.GetStoredVoxelChunk(2));
        Assert.Equal(123, chunk.GetCellValueFast(5, 35, 1));
    }

    [Fact]
    public void ClearingGeneratedSectionRemovesOnlyItsCells() {
        using TerrainColumn chunk = new(null, 1, -3);
        chunk.SetCellValueFast(2, 15, 4, 1);
        chunk.SetCellValueFast(2, 16, 4, 2);
        chunk.SetCellValueFast(15, 31, 15, Terrain.MakeBlockValue(0, 15, 0));
        chunk.SetCellValueFast(1, 32, 0, 3);

        chunk.ClearGeneratedSection(1);

        Assert.Equal(1, chunk.GetCellValueFast(2, 15, 4));
        Assert.Equal(0, chunk.GetCellValueFast(2, 16, 4));
        Assert.Equal(0, chunk.GetCellValueFast(15, 31, 15));
        Assert.Equal(3, chunk.GetCellValueFast(1, 32, 0));
    }

    [Fact]
    public void UniformSkyLightIsVisibleThroughCellAccess() {
        using TerrainColumn chunk = new(null, -2, 3);
        Assert.True(chunk.TrySetUniformAirLight(1, 15));
        Assert.Equal(15, chunk.GetCellLightFast(0, 16, 0));
        Assert.Equal(15, chunk.GetCellLightFast(15, 31, 15));
        Assert.Equal(0, chunk.GetCellLightFast(0, 32, 0));
        Assert.True(chunk.TrySetUniformAirLight(1, 0));
        Assert.Equal(0, chunk.GetCellValueFast(15, 31, 15));
        Assert.True(chunk.TrySetUniformAirLight(1, 15));

        chunk.SetCellValueFast(3, 20, 7, Terrain.MakeBlockValue(3));
        Assert.False(chunk.TrySetUniformAirLight(1, 0));
        Assert.Equal(3, chunk.GetCellContentsFast(3, 20, 7));
        Assert.Equal(15, chunk.GetCellLightFast(3, 21, 7));

        chunk.SetCellValueFast(3, 20, 7, Terrain.MakeBlockValue(0, 15, 0));
        Assert.False(chunk.TrySetUniformAirLight(1, 0));
        Assert.Equal(15, chunk.GetCellLightFast(3, 20, 7));
    }

    [Theory]
    [InlineData(12, 0)]
    [InlineData(0, 1)]
    public void UniformSkyLightKeepsNonAirAndAirWithData(int blockId, int data) {
        using TerrainColumn chunk = new(null, 2, -3);
        chunk.WriteGeneratedSection(new VoxelChunk(new Point3(2, 2, -3), new VoxelValue(blockId, 3, data)));

        Assert.False(chunk.TrySetUniformAirLight(2, 15));
        Assert.Equal(Terrain.MakeBlockValue(blockId, 3, data), chunk.GetCellValueFast(5, 35, 1));
    }

}
