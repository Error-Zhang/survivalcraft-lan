using System.Reflection;
using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public class FurnitureHammerScanTest {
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
        for (int z = 0; z < depth; z += 16) {
            for (int x = 0; x < width; x += 16) {
                TerrainColumn chunk = terrain.AllocateColumn(x / 16, z / 16);
                chunk.State = TerrainColumnState.Valid;
                chunk.IsLoaded = true;
            }
        }
        const int material = 1;
        for (int z = 0; z < depth; z++) {
            for (int y = 0; y < height; y++) {
                for (int x = 0; x < width; x++) {
                    terrain.SetCellValueFast(x, y + 1, z, material);
                }
            }
        }
        Dictionary<Point3, long> collected = new();
        Point3 start = new(width - 1, height, depth - 1);
        object[] args = [start, collected, null, null, null];
        using IDisposable registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new AirBlock()),
            (material, new TestFurnitureMaterialBlock()));
        SubsystemFurnitureBlockBehavior behavior = new() {
            m_project = new BlockRegistryFixture.TestProject(BlockRegistry.Current),
            SubsystemTerrain = new SubsystemTerrain { Terrain = terrain }
        };
        Assert.Equal(expected, (bool)s_scan.Invoke(behavior, args)!);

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
        return (bool)s_confirm.Invoke(behavior, [miner, target, value, now, confirmed])!;
    }

    private static void WithPlatform(int width, int depth, bool supported, Action<SubsystemFurnitureBlockBehavior, CellFace, long> check) {
        using Terrain terrain = new();
        TerrainColumn chunk = terrain.AllocateColumn(0, 0);
        chunk.State = TerrainColumnState.Valid;
        chunk.IsLoaded = true;
        const int material = 1;
        for (int z = 0; z < depth; z++) {
            for (int x = 0; x < width; x++) {
                terrain.SetCellValueFast(x, 10, z, material);
                if (supported) {
                    terrain.SetCellValueFast(x, 9, z, material);
                }
            }
        }
        using IDisposable registry = BlockRegistryFixture.Install(
            (BuiltInBlocks.Air, new TestNonCollidableBlock()),
            (material, new TestFurnitureMaterialBlock()));
        SubsystemFurnitureBlockBehavior behavior = new() {
            m_project = new BlockRegistryFixture.TestProject(BlockRegistry.Current),
            SubsystemTerrain = new SubsystemTerrain { Terrain = terrain }
        };
        check(behavior, new CellFace(width / 2, 10, depth / 2, 4), material);
    }

    private sealed class TestFurnitureMaterialBlock : AirBlock {
        public override bool CanBlockBeBuiltIntoFurniture(long value) => true;
    }

    private sealed class TestNonCollidableBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }
}
