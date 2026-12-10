using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using Game.Gameplay;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TerrainCellMutationTest {
    [Fact]
    public void DigProgressSurvivesLightingButRestartsWhenTheBlockStateChanges() {
        using Terrain world = new();
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((0, new AirBlock()), (1, new CubeBlock()));
        BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
        WorldSettings settings = (WorldSettings)RuntimeHelpers.GetUninitializedObject(typeof(WorldSettings));
        settings.Rules.GameMode = GameMode.Survival;
        SubsystemTime time = new();
        FixedDigTimeMiner miner = new() {
            m_subsystemTerrain = new SubsystemTerrain { Terrain = world },
            m_subsystemGameInfo = new SubsystemGameInfo { WorldSettings = settings },
            m_subsystemTime = time
        };
        typeof(ComponentMiner).GetProperty(nameof(ComponentMiner.RuntimeServices), BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(miner, GameRuntimeServices.ForProject(project));

        world.AllocateColumn(0, 0);
        Point3 target = new(3, 18, 4);
        TerrainRaycastResult hit = new() { CellFace = new CellFace(target, 4) };
        world.SetCellValueFast(target, Terrain.MakeBlockValue(1, 2, 7));
        Assert.False(miner.Dig(hit));

        time.m_gameTime = 2;
        world.SetCellValueFast(target, Terrain.MakeBlockValue(1, 12, 7));
        Assert.False(miner.Dig(hit));
        Assert.Equal(0.5f, miner.DigProgress);

        time.m_gameTime = 3;
        world.SetCellValueFast(target, Terrain.MakeBlockValue(1, 12, 8));
        Assert.False(miner.Dig(hit));
        Assert.Equal(0f, miner.DigProgress);

        world.SetCellValueFast(target, 0);
        Assert.False(miner.Dig(hit, forceComplete: true));
        Assert.Null(miner.DigCellFace);
    }

    [Fact]
    public void HarvestOnlyCreatesDropsAfterTheExpectedCellHasChanged() {
        using Terrain world = new();
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((0, new AirBlock()), (1, new HarvestBlock()));
        BlockRegistryFixture.TestProject project = new(BlockRegistry.Current);
        SubsystemBlockBehaviors behaviors = new() { m_blockBehaviorsByContents = [[], []] };
        project.RegisterSubsystem(new SubsystemGameInfo());
        project.RegisterSubsystem(new SubsystemSky());
        project.RegisterSubsystem(new SubsystemSeasons());
        project.RegisterSubsystem(behaviors);
        project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
        RecordingPickables pickables = new();
        SubsystemTerrain terrain = new() {
            m_project = project, m_subsystemBlockBehaviors = behaviors, m_subsystemPickables = pickables, Terrain = world
        };
        terrain.BindDependencies();
        using TerrainUpdater updater = new(terrain);
        terrain.TerrainUpdater = updater;
        world.AllocateColumn(0, 0);
        Point3 target = new(3, 18, 4);
        long original = Terrain.MakeBlockValue(1, 11, 7);
        world.SetCellValueFast(target, original);

        const string hookName = nameof(ModLoader.TerrainChangeCell);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previous);
        MutatingHook guard = new(target);
        ModsManager.ModHook hook = new(hookName);
        hook.Add(guard);
        ModsManager.SetHookForTesting(hookName, hook);
        try {
            CellFace hit = new(target, 4);
            MinerBlockActions actions = new(new ComponentMiner { m_subsystemTerrain = terrain });
            Assert.False(actions.CompleteDig(hit, original, new BlockPlacementData { CellFace = hit, Value = 0 }, 1));
            Assert.Equal(original, world.GetCellValue(target));
            Assert.Empty(pickables.Spawned);

            guard.Veto = false;
            guard.Replacement = Terrain.MakeBlockValue(1, 6, 23);
            terrain.DestroyCell(1, target.X, target.Y, target.Z, 0, noDrop: false, noParticleSystem: true);
            Assert.Equal(guard.Replacement.Value, world.GetCellValue(target));
            Assert.Empty(pickables.Spawned);

            guard.Replacement = null;
            Assert.True(terrain.TryDestroyCell(1, target, 0, noDrop: false, noParticleSystem: true));
            Assert.Equal(0L, world.GetCellValue(target));
            Assert.Equal((1L, 2), Assert.Single(pickables.Spawned));
        }
        finally {
            if (previous == null) {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else {
                ModsManager.SetHookForTesting(hookName, previous);
            }
        }
    }

    sealed class HarvestBlock : CubeBlock {
        public override void GetDropValues(SubsystemTerrain terrain, long oldValue, long newValue, int toolLevel,
            List<BlockDropValue> dropValues, out bool showDebris) {
            dropValues.Add(new BlockDropValue { Value = 1, Count = 2 });
            showDebris = false;
        }
    }

    sealed class FixedDigTimeMiner : ComponentMiner {
        public override float CalculateDigTime(long digValue, long toolValue) => 4f;
        public override bool IsLevelSufficientForTool(long toolValue) => true;
    }

    sealed class RecordingPickables : SubsystemPickables {
        public List<(long Value, int Count)> Spawned { get; } = [];

        public override Pickable AddPickable(long value, int count, Vector3 position, Vector3? velocity, Matrix? stuckMatrix) {
            Spawned.Add((value, count));
            return null;
        }
    }

    sealed class MutatingHook(Point3 target) : ModLoader {
        public bool Veto { get; set; } = true;
        public long? Replacement { get; set; }

        public override void TerrainChangeCell(SubsystemTerrain terrain, int x, int y, int z, long value, out bool skip) {
            skip = Veto;
            if (Replacement is long replacement) {
                terrain.Terrain.SetCellValueFast(target, replacement);
            }
        }
    }
}
