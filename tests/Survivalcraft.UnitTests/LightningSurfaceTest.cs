using Engine;
using Engine.Voxels;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public class LightningSurfaceTest {
    [Fact]
    public void FindsTheHighestConfirmedSurfaceAndPreservesTieOrder() {
        using Terrain terrain = new();
        TerrainColumn center = Allocate(terrain, 0, 0);
        TerrainColumn north = Allocate(terrain, 0, -1);
        WriteTop(north, 3, 64, 15);
        WriteTop(center, 2, 64, 3);
        WriteTop(center, 0, 160, 0);
        center.ResidentSectionMask &= ~(1u << (160 >> VoxelChunk.SizeBits));
        SubsystemWeather weather = new() { SubsystemTerrain = new SubsystemTerrain { Terrain = terrain } };

        Assert.Equal(new Point3(2, 64, 3), weather.FindLightningSurface(new Point2(4, 2)));

        center.ResidentSectionMask |= 1u << (160 >> VoxelChunk.SizeBits);

        Assert.Equal(new Point3(0, 160, 0), weather.FindLightningSurface(new Point2(4, 2)));
    }

    [Fact]
    public void BoundsAtThePositiveEdgeDoNotIncludeTheOppositeSide() {
        using Terrain terrain = new();
        TerrainColumn east = Allocate(terrain, VoxelChunk.MaximumChunkCoordinate, 0);
        TerrainColumn west = Allocate(terrain, VoxelChunk.MinimumChunkCoordinate, 0);
        WriteTop(east, 15, 32, 0);
        WriteTop(west, 0, 240, 0);
        SubsystemWeather weather = new() { SubsystemTerrain = new SubsystemTerrain { Terrain = terrain } };

        Assert.Equal(new Point3(int.MaxValue, 32, 0), weather.FindLightningSurface(new Point2(int.MaxValue, 0)));
        Assert.Null(weather.FindLightningSurface(new Point2(0, 0)));
    }

    static TerrainColumn Allocate(Terrain terrain, int x, int z) {
        TerrainColumn column = terrain.AllocateColumn(x, z);
        column.UsesLocalSectionStreaming = true;
        column.State = TerrainColumnState.Valid;
        return column;
    }

    static void WriteTop(TerrainColumn column, int localX, int y, int localZ) {
        column.ResidentSectionMask |= 1u << (y >> VoxelChunk.SizeBits);
        column.SetTopHeightFast(localX, localZ, y);
        column.SetCellValueFast(localX, y, localZ, Terrain.MakeBlockValue(1));
    }
}
