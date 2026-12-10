using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class MovingBlockEntityIndexTest {
    static readonly Point3 s_source = new(3, 20, 6);
    static readonly Point3 s_destination = new(4, 20, 6);

    [Fact]
    public void StartAndStopTransferTheEntityAndIgnoreRepeatedCallbacks() {
        using Fixture fixture = new();
        ComponentBlockEntity component = fixture.AddBlock(s_source);

        fixture.Start(s_source);
        fixture.Start(s_source);
        fixture.Stop(s_destination, markStopped: false);

        Assert.Null(fixture.Index.GetBlockEntity(s_source));
        Assert.Null(fixture.Index.GetBlockEntity(s_destination));
        Assert.Equal(s_source, component.Coordinates);
        Assert.Same(fixture.Block, component.MovingBlock);
        Assert.Same(component, fixture.Index.GetBlockEntity(fixture.Block));

        fixture.Stop(s_destination);
        fixture.Stop(s_destination);
        fixture.Start(s_destination);

        Assert.Same(component, fixture.Index.GetBlockEntity(s_destination));
        Assert.Null(fixture.Index.GetBlockEntity(fixture.Block));
        Assert.Null(component.MovingBlock);
        Assert.Equal(s_destination, component.Coordinates);
        Assert.Same(component, fixture.Index.TerrainBlockEntities[s_destination]);
    }

    [Fact]
    public void OccupiedMovingIndexLeavesTheSecondSourceInPlace() {
        using Fixture fixture = new();
        ComponentBlockEntity first = fixture.AddBlock(s_source);
        ComponentBlockEntity second = fixture.AddBlock(s_destination);
        fixture.Start(s_source);

        fixture.Start(s_destination);

        Assert.Same(first, fixture.Index.GetBlockEntity(fixture.Block));
        Assert.Same(second, fixture.Index.GetBlockEntity(s_destination));
        Assert.Null(second.MovingBlock);
        Assert.Equal(s_destination, second.Coordinates);
    }

    [Fact]
    public void OccupiedDestinationPreservesTheMovingEntryUntilItCanBeLanded() {
        using Fixture fixture = new();
        ComponentBlockEntity incoming = fixture.AddBlock(s_source);
        ComponentBlockEntity occupant = fixture.AddBlock(s_destination);
        fixture.Start(s_source);

        fixture.Stop(s_destination);

        Assert.Same(occupant, fixture.Index.GetBlockEntity(s_destination));
        Assert.Same(incoming, fixture.Index.GetBlockEntity(fixture.Block));
        Assert.Same(fixture.Block, incoming.MovingBlock);
        Assert.Equal(s_source, incoming.Coordinates);

        fixture.Project.RemoveEntity(occupant.Entity, disposeEntity: true);
        fixture.Stop(s_destination);
        Assert.Same(incoming, fixture.Index.GetBlockEntity(s_destination));
        Assert.Null(fixture.Index.GetBlockEntity(fixture.Block));
        Assert.Null(incoming.MovingBlock);
        Assert.Equal(s_destination, incoming.Coordinates);
    }

    [Fact]
    public void LateMovementAndRemovalCallbacksDoNotTakeAReplacementEntry() {
        using Fixture fixture = new();
        ComponentBlockEntity replaced = fixture.AddBlock(s_source);
        fixture.Start(s_source);
        fixture.Project.RemoveEntity(replaced.Entity, disposeEntity: true);
        ComponentBlockEntity replacement = fixture.AddBlock(s_destination);

        fixture.Stop(s_destination);
        fixture.Index.OnEntityRemoved(replaced.Entity);
        fixture.Start(s_destination);

        Assert.Same(replacement, fixture.Index.GetBlockEntity(s_destination));
        Assert.Null(replacement.MovingBlock);
        Assert.Null(fixture.Index.GetBlockEntity(fixture.Block));
    }

    sealed class Fixture : IDisposable {
        readonly SubsystemEntityBlockBehavior m_behavior;
        readonly SubsystemMovingBlocks.MovingBlockSet m_set = new();
        public Project Project { get; } = new() { PostponeFireEntityAddedEvents = false };
        public SubsystemBlockEntities Index { get; } = new();
        public MovingBlock Block { get; }

        public Fixture() {
            Project.RegisterSubsystem(Index);
            m_behavior = new SubsystemEntityBlockBehavior { m_subsystemBlockEntities = Index };
            Block = new MovingBlock { MovingBlockSet = m_set };
        }

        public ComponentBlockEntity AddBlock(Point3 coordinates) {
            Entity entity = new() { m_project = Project };
            ComponentBlockEntity component = new() { Coordinates = coordinates, m_entity = entity };
            entity.SetComponentsForTesting([component]);
            Project.AddEntity(entity);
            return component;
        }

        public void Start(Point3 position) => m_behavior.OnBlockStartMoving(1, 0, position.X, position.Y, position.Z, Block);

        public void Stop(Point3 position, bool markStopped = true) {
            m_set.Stop = markStopped;
            m_behavior.OnBlockStopMoving(1, 0, position.X, position.Y, position.Z, Block);
        }

        public void Dispose() => Project.Dispose();
    }
}
