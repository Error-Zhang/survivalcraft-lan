using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class TerrainBrushCaveBoundaryTest {
    const int WaterContents = 7;
    const long Air = BuiltInBlocks.Air;
    static readonly long Stone = Terrain.MakeBlockValue(3, 5, 1 << 19);
    static readonly long Water = Terrain.MakeBlockValue(WaterContents, 11, 1 << 18);

    [Theory]
    [InlineData(0, 6, -1, 0)]
    [InlineData(TerrainColumn.SizeMinusOne, 6, 1, 0)]
    [InlineData(5, 0, 0, -1)]
    [InlineData(5, TerrainColumn.SizeMinusOne, 0, 1)]
    public void SameHeightWaterInAnyNeighborColumnPreventsCarving(int localX, int localZ, int deltaX, int deltaZ) {
        using Terrain terrain = new();
        TerrainColumn target = terrain.AllocateColumn(-2, 3);
        Point3 cell = new(target.Origin.X + localX, 18, target.Origin.Y + localZ);
        Point3 neighborCell = cell + new Point3(deltaX, 0, deltaZ);
        TerrainBrush brush = CreateCarvingBrush(Point3.Zero);
        terrain.SetCellValueFast(cell, Stone);

        Assert.Null(terrain.GetColumnAtCell(neighborCell.X, neighborCell.Z));
        brush.PaintFastAvoidWater(target, cell.X, cell.Y, cell.Z, WaterContents);
        Assert.Equal(Air, terrain.GetCellValueFast(cell));

        terrain.AllocateColumn(target.Coords.X + deltaX, target.Coords.Y + deltaZ);
        terrain.SetCellValueFast(cell, Stone);
        terrain.SetCellValueFast(neighborCell, Water);

        brush.PaintFastAvoidWater(target, cell.X, cell.Y, cell.Z, WaterContents);

        Assert.Equal(Stone, terrain.GetCellValueFast(cell));
        Assert.Equal(Water, terrain.GetCellValueFast(neighborCell));
    }

    [Fact]
    public void SamplesWaterFromParkedNeighborSectionWithoutRestoringIt() {
        using Terrain terrain = new();
        TerrainColumn target = terrain.AllocateColumn(-2, 3);
        TerrainColumn neighbor = terrain.AllocateColumn(-1, 3);
        const int sectionY = 1;
        Point3 cell = new(neighbor.Origin.X - 1, sectionY * VoxelChunk.Size + 2, neighbor.Origin.Y + 6);
        Point3 neighborCell = cell + new Point3(1, 0, 0);
        terrain.SetCellValueFast(cell, Stone);
        terrain.SetCellValueFast(neighborCell, Water);
        neighbor.ParkedSections = new VoxelSectionArchive(neighbor.Coords, 0, TerrainColumn.SlicesCount);
        neighbor.ParkedSections.Park(sectionY, neighbor.GetStoredVoxelChunk(sectionY), new byte[VoxelChunkCodec.MaximumEncodedSizeWithLight]);
        neighbor.ClearGeneratedSection(sectionY);
        TerrainBrush brush = CreateCarvingBrush(Point3.Zero);

        Assert.Equal(Air, terrain.GetCellValueFast(neighborCell));
        brush.PaintFastAvoidWater(target, cell.X, cell.Y, cell.Z, WaterContents);
        Assert.Equal(Stone, terrain.GetCellValueFast(cell));
        Assert.Null(neighbor.GetStoredVoxelChunk(sectionY));

        neighbor.ParkedSections.Release(sectionY);
        brush.PaintFastAvoidWater(target, cell.X, cell.Y, cell.Z, WaterContents);
        Assert.Equal(Air, terrain.GetCellValueFast(cell));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(-1, true)]
    public void SamplesWaterImmediatelyAboveEvenOutsideWriteMask(int waterOffsetY, bool canCarve) {
        using Terrain terrain = new();
        TerrainColumn target = terrain.AllocateColumn(-2, 3);
        const int maxY = VoxelChunk.Size;
        Point3 cell = new(target.Origin.X + 5, maxY - 1, target.Origin.Y + 6);
        Point3 waterCell = cell + new Point3(0, waterOffsetY, 0);
        terrain.SetCellValueFast(cell, Stone);
        terrain.SetCellValueFast(waterCell, Water);
        TerrainBrush brush = CreateCarvingBrush(Point3.Zero);

        brush.PaintFastAvoidWater(target, cell.X, cell.Y, cell.Z, WaterContents, 0, maxY);

        Assert.Equal(canCarve ? Air : Stone, terrain.GetCellValueFast(cell));
        Assert.Equal(Water, terrain.GetCellValueFast(waterCell));
    }

    [Fact]
    public void WritesOnlyInsideTargetColumnAndSelectedHeightRange() {
        using Terrain terrain = new();
        TerrainColumn target = terrain.AllocateColumn(-2, 3);
        TerrainColumn neighbor = terrain.AllocateColumn(-1, 3);
        const int minY = VoxelChunk.Size;
        const int maxY = 2 * VoxelChunk.Size;
        Point3 origin = new(neighbor.Origin.X, minY, neighbor.Origin.Y + 6);
        Point3 targetOffset = new(-1, 0, 0);
        Point3 belowMask = new(-1, -1, 0);
        Point3 aboveMask = new(-1, maxY - minY, 0);
        TerrainBrush brush = CreateCarvingBrush(targetOffset, Point3.Zero, belowMask, aboveMask);
        terrain.SetCellValueFast(origin + targetOffset, Stone);
        terrain.SetCellValueFast(origin, Stone);
        terrain.SetCellValueFast(origin + belowMask, Stone);
        terrain.SetCellValueFast(origin + aboveMask, Stone);

        brush.PaintFastAvoidWater(target, origin.X, origin.Y, origin.Z, WaterContents, minY, maxY);

        Assert.Equal(Air, terrain.GetCellValueFast(origin + targetOffset));
        Assert.Equal(Stone, terrain.GetCellValueFast(origin));
        Assert.Equal(Stone, terrain.GetCellValueFast(origin + belowMask));
        Assert.Equal(Stone, terrain.GetCellValueFast(origin + aboveMask));
    }

    [Fact]
    public void BrushOnTheOppositeWorldEdgeCannotWrapIntoTheTargetColumn() {
        using Terrain terrain = new();
        TerrainColumn target = terrain.AllocateColumn(VoxelChunk.MaximumChunkCoordinate, 0);
        const int localX = TerrainColumn.SizeMinusOne;
        const int y = 18;
        const int z = 5;
        target.SetCellValueFast(localX, y, z, Stone);
        TerrainBrush brush = CreateCarvingBrush(new Point3(-1, 0, 0));

        brush.PaintFast(target, int.MinValue, y, z);
        brush.PaintFastSelective(target, int.MinValue, y, z, Stone);
        brush.PaintFastAvoidWater(target, int.MinValue, y, z, WaterContents);

        Assert.Equal(Stone, target.GetCellValueFast(localX, y, z));
    }

    static TerrainBrush CreateCarvingBrush(params Point3[] offsets) {
        TerrainBrush brush = new();
        foreach (Point3 offset in offsets) {
            brush.AddCell(offset.X, offset.Y, offset.Z, Air);
        }
        brush.Compile();
        return brush;
    }
}
