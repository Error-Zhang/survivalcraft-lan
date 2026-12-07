using System.Runtime.CompilerServices;
using Engine;
using Engine.Voxels;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class MovingBlockSectionReadinessTest {
    [Fact]
    public void RaycastFindsTheNextSolidSetThroughAnEmptyNearerBounds() {
        using BlockRegistryFixture registry = BlockRegistryFixture.Install((1, new CubeBlock()));
        using Terrain terrain = new();
        using MovingBlockFixture fixture = new(terrain, new Vector3(2, 8, 4), new Vector3(2, 8, 4));
        fixture.BlockSet.Blocks = [new MovingBlock { Offset = new Point3(0, 0, -1), Value = 1 }, new MovingBlock { Offset = new Point3(0, 0, 1), Value = 1 }];
        fixture.BlockSet.UpdateBox();
        SubsystemMovingBlocks.MovingBlockSet solid = new() {
            Position = new Vector3(6, 8, 4),
            Blocks = [new MovingBlock { Value = 1 }]
        };
        solid.UpdateBox();
        Assert.True(fixture.MovingBlocks.RegisterMovingBlockSet(solid));
        Vector3 start = new(0.5f, 8.5f, 4.5f);
        Vector3 end = new(8, 8.5f, 4.5f);

        MovingBlocksRaycastResult? motion = fixture.MovingBlocks.RaycastCollidable(start, end, true);
        MovingBlocksRaycastResult? interaction = fixture.MovingBlocks.Raycast(start, end, true);

        Assert.Same(solid, motion?.MovingBlockSet);
        Assert.Same(solid.Blocks[0], motion?.MovingBlock);
        Assert.Equal(5.5f, motion?.Distance);
        Assert.Same(solid.Blocks[0], interaction?.MovingBlock);
        Assert.Null(fixture.MovingBlocks.RaycastCollidable(start, new Vector3(5.9f, 8.5f, 4.5f), true));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(-31, -17)]
    public void ResidentSectionAllowsMovementAgainstAnExactUpperBoundary(int x, int z) {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(x >> 4, z >> 4);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        Assert.Equal(TerrainColumnState.NotLoaded, column.State);
        using MovingBlockFixture fixture = new(terrain, new Vector3(x, 15, z), new Vector3(x + 2, 15, z));

        fixture.MovingBlocks.Update(0.25f);

        Assert.Equal(new Vector3(x + 0.5f, 15, z), fixture.BlockSet.Position);
        Assert.Equal(new Vector3(2, 0, 0), fixture.BlockSet.CurrentVelocity);
    }

    [Fact]
    public void SweptMissingSectionPausesUntilLoadedAndThenDispatchesCollision() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        using MovingBlockFixture fixture = new(terrain, new Vector3(4, 14.75f, 4), new Vector3(4, 16.25f, 4));
        fixture.BlockSet.CurrentVelocity = Vector3.UnitY;
        fixture.BlockSet.Acceleration = 8;
        List<Point3> collisions = [];
        fixture.MovingBlocks.CollidedWithTerrain += (_, cell) => collisions.Add(cell);

        fixture.MovingBlocks.Update(0.25f);
        fixture.MovingBlocks.Update(0.25f);

        Assert.Equal(fixture.BlockSet.StartPosition, fixture.BlockSet.Position);
        Assert.Equal(Vector3.Zero, fixture.BlockSet.CurrentVelocity);
        Assert.Equal(2, fixture.BlockSet.Speed);
        Assert.Empty(collisions);
        Assert.False(fixture.BlockSet.Stop);

        column.ResidentSectionMask = 3;
        terrain.SetCellValueFast(4, 16, 4, 1);
        fixture.MovingBlocks.Update(0.25f);

        Assert.Equal(15.7f, fixture.BlockSet.Position.Y, 4);
        Assert.Equal(4, fixture.BlockSet.Speed);
        Assert.Equal(new Point3(4, 16, 4), Assert.Single(collisions));
    }

    [Fact]
    public void NonStreamedColumnStillWaitsForContentsGeneration() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        using MovingBlockFixture fixture = new(terrain, new Vector3(4, 15, 4), new Vector3(6, 15, 4));

        fixture.MovingBlocks.Update(0.25f);
        Assert.Equal(fixture.BlockSet.StartPosition, fixture.BlockSet.Position);

        column.State = TerrainColumnState.InvalidLight;
        fixture.MovingBlocks.Update(0.25f);
        Assert.Equal(new Vector3(4.5f, 15, 4), fixture.BlockSet.Position);
    }

    [Fact]
    public void TerrainScanContinuesWithCurrentDataAfterCollisionCallback() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        column.ResidentSectionMask = 1;
        column.SetCellValueFast(4, 14, 4, 1);
        column.SetCellValueFast(4, 15, 4, 1);
        column.SetCellValueFast(4, 16, 4, 1);
        using MovingBlockFixture fixture = new(terrain, new Vector3(4, 14, 4), new Vector3(4, 14, 4));
        fixture.BlockSet.Blocks.Add(new MovingBlock { Offset = new Point3(0, 2, 0), Value = 1 });
        fixture.BlockSet.UpdateBox();
        List<Point3> collisions = [];
        fixture.MovingBlocks.CollidedWithTerrain += (_, cell) => {
            collisions.Add(cell);
            column.SetCellValueFast(4, 15, 4, 0);
        };

        fixture.MovingBlocks.TerrainCollision(fixture.BlockSet);

        Assert.Equal(new Point3(4, 14, 4), Assert.Single(collisions));
    }

    [Fact]
    public void TerrainScanCanHitTheLastRepresentableCellWithoutWrapping() {
        using Terrain terrain = new();
        TerrainColumn last = terrain.AllocateColumn(VoxelChunk.MaximumChunkCoordinate, 0);
        last.UsesLocalSectionStreaming = true;
        last.ResidentSectionMask = 1;
        last.SetCellValueFast(TerrainColumn.SizeMinusOne, 8, 2, 1);
        Vector3 anchor = new(2147483648f, 8, 2);
        using MovingBlockFixture fixture = new(terrain, anchor, anchor);
        fixture.BlockSet.Blocks[0] = new MovingBlock { Offset = new Point3(-1, 0, 0), Value = 1 };
        fixture.BlockSet.UpdateBox();
        List<Point3> collisions = [];
        fixture.MovingBlocks.CollidedWithTerrain += (_, cell) => collisions.Add(cell);

        fixture.MovingBlocks.TerrainCollision(fixture.BlockSet);

        Assert.Equal(new Point3(int.MaxValue, 8, 2), Assert.Single(collisions));
    }

    [Fact]
    public void EmptyMovingSetUsesColumnReadinessAndStillCompletes() {
        using Terrain terrain = new();
        TerrainColumn column = terrain.AllocateColumn(0, 0);
        column.UsesLocalSectionStreaming = true;
        using MovingBlockFixture fixture = new(terrain, new Vector3(4, 16, 4), new Vector3(4.5f, 16, 4));
        fixture.BlockSet.Blocks.Clear();
        fixture.BlockSet.UpdateBox();
        int stops = 0;
        fixture.MovingBlocks.Stopped += _ => stops++;

        fixture.MovingBlocks.Update(0.25f);
        Assert.Equal(fixture.BlockSet.StartPosition, fixture.BlockSet.Position);
        Assert.Equal(0, stops);

        column.State = TerrainColumnState.InvalidLight;
        fixture.MovingBlocks.Update(0.25f);
        Assert.Equal(fixture.BlockSet.TargetPosition, fixture.BlockSet.Position);
        Assert.Equal(1, stops);
    }

    [Fact]
    public void UpdateHookCanRemoveAndRegisterSetsWithoutAdvancingNewRegistrations() {
        using Terrain world = new();
        world.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        using MovingBlockFixture fixture = new(world, new Vector3(1, 8, 1), new Vector3(7, 8, 1));
        SubsystemMovingBlocks subsystem = fixture.MovingBlocks;
        SubsystemMovingBlocks.MovingBlockSet replaced = RegisterSet(subsystem, new Vector3(4, 8, 1), new Vector3(9, 8, 1));
        SubsystemMovingBlocks.MovingBlockSet added = null;
        List<IMovingBlockSet> seen = [];
        MovingBlockHooks loader = new() {
            Updating = set => {
                seen.Add(set);
                if (set == fixture.BlockSet) {
                    subsystem.RemoveMovingBlockSet(set);
                    subsystem.RemoveMovingBlockSet(replaced);
                    Assert.True(subsystem.RegisterMovingBlockSet(replaced));
                    added = RegisterSet(subsystem, new Vector3(8, 8, 1), new Vector3(12, 8, 1));
                    subsystem.Update(0.25f);
                }
            }
        };
        using HookScope hooks = new(nameof(ModLoader.OnMovingBlockSetUpdate), loader);

        subsystem.Update(0.25f);

        Assert.Same(fixture.BlockSet, Assert.Single(seen));
        Assert.Equal(fixture.BlockSet.StartPosition, fixture.BlockSet.Position);
        Assert.Equal(replaced.StartPosition, replaced.Position);
        Assert.Equal(added.StartPosition, added.Position);
        Assert.Equal([replaced, added], subsystem.ActiveMovingBlockSets);

        subsystem.Update(0.25f);

        Assert.Equal(4.5f, replaced.Position.X);
        Assert.Equal(8.5f, added.Position.X);
        Assert.Equal([fixture.BlockSet, replaced, added], seen);
    }

    [Fact]
    public void CollisionCallbackRemovalCancelsRemainingContactsAndTheOldStop() {
        using Terrain world = new();
        TerrainColumn column = world.AllocateColumn(0, 0);
        column.State = TerrainColumnState.Valid;
        world.SetCellValueFast(4, 8, 4, 1);
        world.SetCellValueFast(5, 8, 4, 1);
        using MovingBlockFixture fixture = new(world, new Vector3(4, 8, 4), new Vector3(4.5f, 8, 4));
        SubsystemMovingBlocks subsystem = fixture.MovingBlocks;
        List<Point3> contacts = [];
        int lateContacts = 0;
        int stops = 0;
        subsystem.CollidedWithTerrain += (set, cell) => {
            contacts.Add(cell);
            subsystem.RemoveMovingBlockSet(set);
            Assert.True(subsystem.RegisterMovingBlockSet(fixture.BlockSet));
        };
        subsystem.CollidedWithTerrain += (_, _) => lateContacts++;
        subsystem.Stopped += _ => stops++;

        subsystem.Update(0.25f);

        Assert.Equal(new Point3(4, 8, 4), Assert.Single(contacts));
        Assert.Equal(0, lateContacts);
        Assert.Equal(0, stops);
        Assert.False(fixture.BlockSet.Stop);
        Assert.Same(fixture.BlockSet, Assert.Single(subsystem.ActiveMovingBlockSets));
    }

    [Fact]
    public void StoppedCallbackCannotStopAnotherPendingOrReregisteredSet() {
        using Terrain world = new();
        world.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        using MovingBlockFixture fixture = new(world, new Vector3(1, 8, 1), new Vector3(1, 8, 1));
        SubsystemMovingBlocks subsystem = fixture.MovingBlocks;
        SubsystemMovingBlocks.MovingBlockSet other = RegisterSet(subsystem, new Vector3(4, 8, 1), new Vector3(4, 8, 1));
        List<IMovingBlockSet> declaredStops = [];
        MovingBlockHooks loader = new() { NetworkStopped = set => declaredStops.Add(set) };
        using HookScope hooks = new(nameof(ModLoader.OnNetworkMovingBlockRemoved), loader);
        List<IMovingBlockSet> stopped = [];
        int lateStops = 0;
        subsystem.Stopped += set => {
            stopped.Add(set);
            if (set == fixture.BlockSet) {
                subsystem.RemoveMovingBlockSet(other);
                subsystem.RemoveMovingBlockSet(set);
                fixture.BlockSet.TargetPosition = new Vector3(6, 8, 1);
                Assert.True(subsystem.RegisterMovingBlockSet(fixture.BlockSet));
            }
        };
        subsystem.Stopped += _ => lateStops++;

        subsystem.Update(0.25f);

        Assert.Same(fixture.BlockSet, Assert.Single(stopped));
        Assert.Same(fixture.BlockSet, Assert.Single(subsystem.ActiveMovingBlockSets));
        Assert.Equal(0, lateStops);
        Assert.Empty(declaredStops);
        Assert.False(fixture.BlockSet.Stop);

        subsystem.Update(0.25f);
        Assert.Equal(1.5f, fixture.BlockSet.Position.X);
    }

    static SubsystemMovingBlocks.MovingBlockSet RegisterSet(SubsystemMovingBlocks subsystem, Vector3 start, Vector3 target) {
        SubsystemMovingBlocks.MovingBlockSet set = new() {
            Position = start, StartPosition = start, TargetPosition = target,
            Speed = 2, Blocks = [new MovingBlock { Value = 1 }]
        };
        set.UpdateBox();
        Assert.True(subsystem.RegisterMovingBlockSet(set));
        return set;
    }

    sealed class MovingBlockHooks : ModLoader {
        public Action<IMovingBlockSet> Updating { get; init; }
        public Action<IMovingBlockSet> NetworkStopped { get; init; }

        public override void OnMovingBlockSetUpdate(IMovingBlockSet set, SubsystemMovingBlocks subsystem, bool previousSkip, out bool skipVanilla) {
            Updating?.Invoke(set);
            skipVanilla = false;
        }

        public override void OnNetworkMovingBlockRemoved(IMovingBlockSet set, bool isCrash) {
            if (isCrash) {
                NetworkStopped?.Invoke(set);
            }
        }
    }

    sealed class HookScope : IDisposable {
        readonly string m_name;
        readonly ModsManager.ModHook m_previous;

        public HookScope(string name, ModLoader loader) {
            m_name = name;
            ModsManager.ModHooks.TryGetValue(name, out m_previous);
            ModsManager.ModHooks[name] = new ModsManager.ModHook(name) { Loaders = [loader] };
        }

        public void Dispose() {
            if (m_previous == null) {
                ModsManager.ModHooks.Remove(m_name);
            }
            else {
                ModsManager.ModHooks[m_name] = m_previous;
            }
        }
    }

    private sealed class MovingBlockFixture : IDisposable {
        private readonly TerrainUpdater m_updater;

        public MovingBlockFixture(Terrain terrain, Vector3 start, Vector3 target) {
            Project project = new();
            project.RegisterSubsystem(new SubsystemGameInfo());
            project.RegisterSubsystem(new SubsystemSky());
            project.RegisterSubsystem(new SubsystemSeasons());
            project.RegisterSubsystem(new SubsystemBlockBehaviors());
            project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain subsystemTerrain = new() { m_project = project, Terrain = terrain };
            m_updater = new TerrainUpdater(subsystemTerrain);
            subsystemTerrain.TerrainUpdater = m_updater;
            MovingBlocks = new SubsystemMovingBlocks {
                m_subsystemTerrain = subsystemTerrain,
                m_subsystemTime = new SubsystemTime { m_gameTimeDelta = 0.25f }
            };
            BlockSet = new SubsystemMovingBlocks.MovingBlockSet {
                StartPosition = start,
                Position = start,
                TargetPosition = target,
                Speed = 2,
                Blocks = [new MovingBlock { Value = 1 }]
            };
            BlockSet.UpdateBox();
            Assert.True(MovingBlocks.RegisterMovingBlockSet(BlockSet));
        }

        public SubsystemMovingBlocks MovingBlocks { get; }

        public SubsystemMovingBlocks.MovingBlockSet BlockSet { get; }

        public void Dispose() => m_updater.Dispose();
    }
}
