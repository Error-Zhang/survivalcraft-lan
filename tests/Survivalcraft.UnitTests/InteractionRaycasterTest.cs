using Engine;
using Game;
using Game.Gameplay;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class InteractionRaycasterTest {
    [Fact]
    public void NestedCastKeepsOuterReachAndResult() {
        const int blockId = 4095;
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((blockId, new TargetBlock()));
        Ray3 ray = new(Vector3.Zero, Vector3.UnitX);
        RecursiveTerrain terrain = new();
        InteractionRaycaster raycaster = new(GameRuntimeServices.Application, terrain, null, null);
        int depth = 0;
        terrain.Check = predicate => {
            if (depth == 1) {
                Assert.False(predicate(blockId, 2f));
                return null;
            }
            Assert.True(predicate(blockId, 2f));
            depth++;
            Assert.IsType<Ray3>(raycaster.Cast(ray, RaycastMode.Digging, null, Vector3.Zero, 1f, true, false, false));
            depth--;
            Assert.True(predicate(blockId, 2f));
            return new TerrainRaycastResult { Distance = 2f, Value = blockId };
        };

        TerrainRaycastResult hit = Assert.IsType<TerrainRaycastResult>(raycaster.Cast(ray, RaycastMode.Digging, null, Vector3.Zero, 5f, true, false, false));
        Assert.Equal(2f, hit.Distance);
        Assert.Equal(blockId, hit.Value);
    }

    sealed class RecursiveTerrain : SubsystemTerrain {
        public Func<Func<long, float, bool>, TerrainRaycastResult?> Check { get; set; }

        public override TerrainRaycastResult? Raycast(Vector3 start, Vector3 end, bool useInteractionBoxes, bool skipAirBlocks,
            Func<long, float, bool> action) => Check(action);
    }

    sealed class TargetBlock : CubeBlock {
        public override bool GetIsDiggingTransparent(long value) => false;
    }
}
