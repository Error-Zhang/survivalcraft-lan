using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class TerrainBrushExtentTest {
    [Fact]
    public void WideCellsHaveUniqueKeysAndKeepCompiledOrderAndBounds() {
        TerrainBrush brush = new();
        Point3[] positions = [
            new(short.MinValue, short.MinValue, -2),
            new(64, 128, -1),
            new(65, -128, -1),
            new(short.MaxValue, short.MinValue, -1),
            new(short.MinValue, short.MaxValue, 0),
            new(short.MaxValue, short.MaxValue, short.MaxValue)
        ];
        for (int index = positions.Length - 1; index >= 0; index--) {
            Point3 point = positions[index];
            brush.AddCell(point.X, point.Y, point.Z, (long)index + 1);
        }
        Assert.Equal(positions.Length, positions.Select(point => TerrainBrush.Key(point.X, point.Y, point.Z)).Distinct().Count());
        brush.Replace(1, VoxelValue.MaximumBlockId);
        brush.CalculateBounds(out Point3 min, out Point3 max);
        brush.Compile();
        brush.Compile();

        Assert.Equal(16, Unsafe.SizeOf<TerrainBrush.Cell>());
        Assert.Equal(positions.Length, brush.Cells.Length);
        Assert.Equal(new Point3(short.MinValue, short.MinValue, -2), min);
        Assert.Equal(new Point3(short.MaxValue), max);
        brush.CalculateBounds(out Point3 compiledMin, out Point3 compiledMax);
        Assert.Equal(min, compiledMin);
        Assert.Equal(max, compiledMax);
        for (int index = 0; index < positions.Length; index++) {
            TerrainBrush.Cell cell = brush.Cells[index];
            Assert.Equal(positions[index], new Point3(cell.X, cell.Y, cell.Z));
            long expected = index == 0 ? VoxelValue.MaximumBlockId : index + 1L;
            Assert.Equal(expected, brush.GetValue(positions[index]));
        }
        Assert.Null(brush.GetValue(short.MaxValue + 1, 0, 0));
        Assert.Null(brush.GetValue(0, 0, 0));
        Assert.Throws<InvalidOperationException>(() => brush.AddCell(0, 0, 0, 1L));
    }

    [Fact]
    public void ValidatesWholeVolumesBeforePaintingAndSupportsRaysAtBoundary() {
        TerrainBrush brush = new();
        List<Point3> painted = [];
        TerrainBrush.Brush paint = (Func<Point3, long?>)(point => {
            painted.Add(point);
            return 1;
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => brush.AddCell(int.MaxValue, 0, 0, paint));
        Assert.Throws<ArgumentOutOfRangeException>(() => brush.AddBox(short.MaxValue, 0, 0, 2, 1, 1, paint));
        Assert.Throws<ArgumentOutOfRangeException>(() => brush.AddBox(0, 0, 0, int.MaxValue, 1, 1, paint));
        Assert.Throws<ArgumentOutOfRangeException>(() => brush.AddRay(short.MaxValue - 4, 0, 0, short.MaxValue, 0, 0, 2, 1, 1, paint));
        Assert.Empty(painted);

        brush.AddRay(short.MaxValue - 4, 0, 0, short.MaxValue, 0, 0, 1, 1, 1, paint);
        Assert.Contains(new Point3(short.MaxValue, 0, 0), painted);
        Assert.Equal(1L, brush.GetValue(short.MaxValue, 0, 0));
        Assert.Equal(1, brush.CountBox(short.MaxValue, 0, 0, 2, 1, 1, 1L));
    }

    [Fact]
    public void PaintsWideOffsetsWithoutWrappingWorldCoordinates() {
        using Terrain terrain = new();
        TerrainColumn near = terrain.AllocateColumn(20, -20);
        TerrainColumn oppositeEdge = terrain.AllocateColumn(VoxelChunk.MinimumChunkCoordinate, 0);
        TerrainBrush brush = new();
        brush.AddCell(320, 2, -320, 17L);
        brush.AddCell(1, 0, 0, 18L);
        brush.Compile();

        brush.PaintFast(near, 0, 10, 0);
        Assert.Equal(17L, near.GetCellValueFast(0, 12, 0));

        brush.PaintFast(terrain, int.MaxValue, 10, 0, int.MinValue, int.MinValue + TerrainColumn.Size, 0, TerrainColumn.Height, 0, TerrainColumn.Size);
        Assert.Equal(0L, oppositeEdge.GetCellValueFast(0, 10, 0));
    }
}
