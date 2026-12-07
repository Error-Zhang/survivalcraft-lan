using System.Collections.Frozen;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class MovingBlockCanvasTest {
    [Fact]
    public void WideCanvasCopiesEnvironmentBeforeGeneratingBlocksAcrossColumnBoundary() {
        using Terrain world = new();
        using Terrain canvas = new();
        RecordingBlock moving = new();
        BlockRegistrySnapshot empty = BlockRegistrySnapshot.Empty;
        BlockRegistrySnapshot registry = new(empty.Blocks.SetItem(0, new AirBlock()).SetItem(1, moving).SetItem(2, new ShadowBlock()),
            empty.FluidBlocks, FrozenDictionary<string, int>.Empty, FrozenDictionary<Type, int>.Empty, empty.BlockTypeToOriginalIndex,
            FrozenDictionary<string, int>.Empty, empty.BlockIdsByIndex, empty.Categories, empty.Recipes,
            new BuiltInBlocks.Indices(new MaterialIds()));
        BlockRegistryFixture.TestProject project = new(registry);
        SubsystemTerrain terrain = new() { m_project = project, Terrain = world };
        terrain.BindDependencies();
        SubsystemMovingBlocks subsystem = new() {
            m_subsystemTerrain = terrain,
            m_blockGeometryGenerator = new BlockGeometryGenerator { Terrain = canvas }
        };
        SubsystemMovingBlocks.MovingBlockSet blocks = new() {
            Position = new Vector3(-32, 15, 7),
            Blocks = [new MovingBlock { Value = 1 }, new MovingBlock { Offset = new Point3(47, 0, 0), Value = 1 }],
            Geometry = new TerrainGeometry()
        };
        blocks.UpdateBox();
        TerrainColumn environment = world.AllocateColumn(0, 0);
        environment.UsesLocalSectionStreaming = true;
        environment.ResidentSectionMask = 1;
        environment.SetTemperatureFast(15, 7, 11);
        environment.SetHumidityFast(15, 7, 8);
        environment.SetCellValueFast(15, 15, 7, Terrain.MakeBlockValue(0, 12, 0));
        environment.SetCellValueFast(15, 16, 7, Terrain.MakeBlockValue(0, 15, 0));

        subsystem.GenerateGeometry(blocks);

        Assert.Equal([(new Point3(1, 16, 1), 0), (new Point3(48, 16, 1), 12)], moving.Emitted);
        Assert.Equal(11, canvas.GetTemperature(48, 1));
        Assert.Equal(8, canvas.GetHumidity(48, 1));
        Assert.Equal(0, canvas.GetCellLight(48, 17, 1));
        Assert.NotNull(canvas.GetColumnAtCell(49, 1));
    }

    sealed class MaterialIds : Dictionary<string, int>, IReadOnlyDictionary<string, int> {
        int IReadOnlyDictionary<string, int>.this[string id] => id == "shadow" ? 2 : 0;
    }

    sealed class RecordingBlock : CubeBlock {
        public List<(Point3 Cell, int Light)> Emitted { get; } = [];

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Emitted.Add((new Point3(x, y, z), Terrain.ExtractLight(value)));
        }
    }
}
