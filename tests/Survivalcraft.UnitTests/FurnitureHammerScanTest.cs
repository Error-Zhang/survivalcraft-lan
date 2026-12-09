using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class FurnitureHammerScanTest {
    private const int Material = 1;

    private static readonly MethodInfo s_scan = typeof(SubsystemFurnitureBlockBehavior)
        .GetMethod("TryCollectFurnitureBlocks", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [Theory]
    [InlineData(32, 1, 1, true)]
    [InlineData(64, 1, 1, true)]
    [InlineData(1, 64, 1, true)]
    [InlineData(1, 1, 64, true)]
    [InlineData(256, 1, 1, true)]
    [InlineData(257, 1, 1, false)]
    [InlineData(16, 16, 16, true)]
    [InlineData(16, 16, 17, false)]
    public void ScanAcceptsExactLimitsAndRejectsLargerConnectedStructures(int width, int height, int depth, bool expected) {
        using Terrain terrain = new();
        for (int z = -1; z <= depth >> TerrainColumn.SizeBits; z++) {
            for (int x = -1; x <= width >> TerrainColumn.SizeBits; x++) {
                terrain.AllocateColumn(x, z).State = TerrainColumnState.Valid;
            }
        }
        for (int z = 0; z < depth; z++) {
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    terrain.SetCellValueFast(x, y + 1, z, Material);
                }
            }
        }
        Dictionary<Point3, long> collected = new();
        Point3 start = new(width - 1, height, depth - 1);
        object[] args = [start, collected, null, null, null];
        using ScanFixture fixture = new(terrain);
        Assert.Equal(expected, (bool)s_scan.Invoke(fixture.Behavior, args)!);

        if (expected) {
            Assert.Equal(width * height * depth, collected.Count);
            Assert.Equal(new Point3(0, 1, 0), (Point3)args[2]!);
            Assert.Equal(start, (Point3)args[3]!);
            Assert.Null(args[4]);
        }
        else {
            Assert.Equal(LanguageControl.Get(SubsystemFurnitureBlockBehavior.fName, width == 257 ? 2 : 8), args[4]);
            Assert.Equal(width == 257 ? 256 : 4096, collected.Count);
        }
    }

    [Fact]
    public void RetryAtVerticalSectionBoundaryIncludesResidentAirAndNewlyLoadedMaterial() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        Point3 start = new(4, 15, 4);
        terrain.SetCellValueFast(start.X, start.Y, start.Z, Material);
        using ScanFixture fixture = new(terrain);

        Assert.False(Scan(fixture.Behavior, start, out _, out string error));
        Assert.Equal(LanguageControl.Get(SubsystemFurnitureBlockBehavior.fName, 10), error);

        column.ResidentSectionMask = 3;
        Assert.True(Scan(fixture.Behavior, start, out var values, out error));
        Assert.Null(error);
        Assert.Equal(start, Assert.Single(values).Key);

        terrain.SetCellValueFast(start.X, start.Y + 1, start.Z, Material);
        Assert.True(Scan(fixture.Behavior, start, out values, out _));
        Assert.Equal(2, values.Count);
        Assert.True(values.ContainsKey(start + Point3.UnitY));
    }

    [Fact]
    public void MissingNeighborColumnWaitsForResidentAir() {
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        Point3 start = new(15, 10, 4);
        terrain.SetCellValueFast(start.X, start.Y, start.Z, Material);
        using ScanFixture fixture = new(terrain);

        Assert.False(Scan(fixture.Behavior, start, out _, out string error));
        Assert.Equal(LanguageControl.Get(SubsystemFurnitureBlockBehavior.fName, 10), error);

        terrain.AllocateColumn(1, 0).State = TerrainColumnState.Valid;
        Assert.True(Scan(fixture.Behavior, start, out var values, out _));
        Assert.Equal(start, Assert.Single(values).Key);
    }

    [Theory]
    [InlineData(TerrainGenerationMode.Continent, false, false, false)]
    [InlineData(TerrainGenerationMode.Island, false, false, false)]
    [InlineData(TerrainGenerationMode.Continent, true, false, true)]
    [InlineData(TerrainGenerationMode.Continent, false, true, true)]
    [InlineData(TerrainGenerationMode.FlatContinent, false, false, true)]
    [InlineData(TerrainGenerationMode.FlatIsland, false, false, true)]
    public void HostChecksTerrainModeAndDurableEdits(TerrainGenerationMode mode, bool dirty, bool persisted, bool allowed) {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.IsLoaded = true;
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        column.DirtySectionMask = dirty ? 1u : 0u;
        if (persisted) {
            column.MarkTerrainEditsPersisted();
        }
        Point3 start = new(4, 10, 4);
        terrain.SetCellValueFast(start.X, start.Y, start.Z, Material);
        using ScanFixture fixture = new(terrain, mode);

        Assert.Equal(allowed, Scan(fixture.Behavior, start, out _, out string error));
        Assert.Equal(allowed ? null : LanguageControl.Get(SubsystemFurnitureBlockBehavior.fName, 4), error);
    }

    [Fact]
    public void ClientPreviewsLoadedNaturalShapeWhileHostRequiresEditProvenance() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.NetworkSectionMask = column.ResidentSectionMask = 1;
        column.UsesLocalSectionStreaming = true;
        Point3 start = new(4, 10, 4);
        terrain.SetCellValueFast(start.X, start.Y, start.Z, Material);
        using ScanFixture fixture = new(terrain, TerrainGenerationMode.Continent);
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = static () => true;
            Assert.True(Scan(fixture.Behavior, start, out var values, out _));
            Assert.Equal(start, Assert.Single(values).Key);

            NetworkManager.IsClientRunningFunc = static () => false;
            Assert.False(Scan(fixture.Behavior, start, out _, out string error));
            Assert.Equal(LanguageControl.Get(SubsystemFurnitureBlockBehavior.fName, 4), error);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    private static bool Scan(SubsystemFurnitureBlockBehavior behavior, Point3 start, out Dictionary<Point3, long> values, out string error) {
        values = [];
        object[] args = [start, values, null, null, null];
        bool success = (bool)s_scan.Invoke(behavior, args)!;
        error = (string)args[4];
        return success;
    }

    private static readonly MethodInfo s_consume = typeof(SubsystemFurnitureBlockBehavior)
        .GetMethod("ConsumeHammerConfirmation", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly MethodInfo s_confirm = typeof(SubsystemFurnitureBlockBehavior)
        .GetMethod("ShouldConfirmHammerScan", BindingFlags.Instance | BindingFlags.NonPublic)!;

    [Theory]
    [InlineData(9, 9, true, 4, true)]
    [InlineData(9, 9, false, 4, false)]
    [InlineData(9, 1, true, 4, false)]
    [InlineData(9, 9, true, 1, false)]
    public void WarnsForSupportedWideGroundButNotFurnitureShapes(int width, int depth, bool supported, int face, bool expected) {
        WithPlatform(width, depth, supported, (behavior, target, value) => {
            target.Face = face;
            Assert.Equal(expected, ShouldConfirm(behavior, new ComponentMiner(), target, value, 10));
        });
    }

    [Theory]
    [InlineData(3.0, 0, false, false, false, false)]
    [InlineData(3.01, 0, false, false, false, true)]
    [InlineData(1.0, 1, false, false, false, true)]
    [InlineData(1.0, 0, true, false, false, true)]
    [InlineData(1.0, 0, false, true, false, true)]
    [InlineData(1.0, 0, false, false, true, false)]
    public void ConfirmationIsOneShotAndOnlyAppliesToTheSameTargetAndPlayer(
        double delay, int move, bool differentMiner, bool changedBlock, bool changedLight, bool warnAgain
    ) {
        WithPlatform(9, 9, true, (behavior, target, value) => {
            ComponentMiner miner = new();
            Assert.True(ShouldConfirm(behavior, miner, target, value, 10));
            ComponentMiner nextMiner = differentMiner ? new ComponentMiner() : miner;
            CellFace nextTarget = new(target.X + move, target.Y, target.Z, target.Face);
            long nextValue = changedBlock ? Terrain.ReplaceData(value, 1) : value;
            if (changedLight) {
                nextValue = Terrain.ReplaceLight(value, 10);
            }
            Assert.Equal(warnAgain, ShouldConfirm(behavior, nextMiner, nextTarget, nextValue, 10 + delay));
            if (!warnAgain) {
                Assert.True(ShouldConfirm(behavior, miner, target, value, 10 + delay + 0.01));
            }
        });
    }

    private static bool ShouldConfirm(SubsystemFurnitureBlockBehavior behavior, ComponentMiner miner, CellFace target, long value, double now) {
        bool confirmed = (bool)s_consume.Invoke(behavior, [miner, target, value, now])!;
        object[] args = [miner, target, value, now, confirmed, null];
        bool shouldConfirm = (bool)s_confirm.Invoke(behavior, args)!;
        Assert.True((bool)args[5]);
        return shouldConfirm;
    }

    private static void WithPlatform(int width, int depth, bool supported, Action<SubsystemFurnitureBlockBehavior, CellFace, long> check) {
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        terrain.AllocateColumn(-1, 0).State = TerrainColumnState.Valid;
        terrain.AllocateColumn(0, -1).State = TerrainColumnState.Valid;
        for (int z = 0; z < depth; z++) {
            for (int x = 0; x < width; x++) {
                terrain.SetCellValueFast(x, 10, z, Material);
                if (supported) {
                    terrain.SetCellValueFast(x, 9, z, Material);
                }
            }
        }
        using ScanFixture fixture = new(terrain);
        check(fixture.Behavior, new CellFace(width / 2, 10, depth / 2, 4), Material);
    }

    private sealed class ScanFixture : IDisposable {
        private readonly BlockRegistryFixture m_registry;
        private readonly TerrainUpdater m_updater;

        public ScanFixture(Terrain terrain, TerrainGenerationMode mode = TerrainGenerationMode.FlatContinent) {
            m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new TestNonCollidableBlock()), (Material, new TestFurnitureMaterialBlock()));
            BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
            WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
            settings.TerrainRules.TerrainGenerationMode = mode;
            SubsystemGameInfo gameInfo = new() { WorldSettings = settings };
            project.RegisterSubsystem(gameInfo);
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain subsystemTerrain = new() { m_project = project, Terrain = terrain };
            m_updater = new TerrainUpdater(subsystemTerrain);
            subsystemTerrain.TerrainUpdater = m_updater;
            Behavior = new SubsystemFurnitureBlockBehavior {
                m_project = project,
                m_subsystemGameInfo = gameInfo,
                SubsystemTerrain = subsystemTerrain
            };
        }

        public SubsystemFurnitureBlockBehavior Behavior { get; }

        public void Dispose() {
            m_updater.Dispose();
            m_registry.Dispose();
        }
    }

    private sealed class TestFurnitureMaterialBlock : AirBlock {
        public override bool CanBlockBeBuiltIntoFurniture(long value) => true;
    }

    private sealed class TestNonCollidableBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }
}
