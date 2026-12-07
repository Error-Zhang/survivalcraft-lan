using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class PickableSectionReadinessTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovingPickableWaitsForMissingSectionAndBouncesWhenItsContentsArrive(bool client) {
        using Fixture fixture = new();
        Func<bool> previousClient = NetworkManager.IsClientRunningFunc;
        try {
            NetworkManager.IsClientRunningFunc = () => client;
            fixture.Column.ResidentSectionMask = 1;
            fixture.Column.NetworkSectionMask = 1;
            Vector3 start = new(5.5f, 15.75f, 5.5f);
            Pickable pickable = fixture.CreatePickable(start, Vector3.UnitY);

            pickable.Update(0.5f);

            Assert.Equal(start, pickable.Position);
            Assert.Equal(Vector3.UnitY, pickable.Velocity);
            Assert.False(pickable.ToRemove);

            fixture.Terrain.SetCellValueFast(5, 16, 5, 1);
            fixture.Column.ResidentSectionMask = 3;
            fixture.Column.NetworkSectionMask = 3;
            Assert.Equal(TerrainColumnState.NotLoaded, fixture.Column.State);
            Assert.Equal(TerrainColumnState.NotLoaded, fixture.Column.ThreadState);

            pickable.Update(0.5f);

            Assert.Equal(start, pickable.Position);
            Assert.Equal(-5.25f * MathF.Sqrt(0.5f), pickable.Velocity.Y, 4);
            Assert.False(pickable.ToRemove);
        }
        finally {
            NetworkManager.IsClientRunningFunc = previousClient;
        }
    }

    [Fact]
    public void AttractedPickableWaitsAtSeamAndResumesItsExistingMovement() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        Vector3 start = new(5.5f, 15.75f, 5.5f);
        Vector3 target = new(5.5f, 17.75f, 5.5f);
        Pickable pickable = fixture.CreatePickable(start, Vector3.UnitY);
        pickable.FlyToPosition = target;

        pickable.Update(0.5f);

        Assert.Equal(start, pickable.Position);
        Assert.Equal(Vector3.UnitY, pickable.Velocity);
        Assert.Equal(target, pickable.FlyToPosition);

        fixture.Terrain.SetCellValueFast(5, 16, 5, 1);
        fixture.Column.ResidentSectionMask = 3;
        pickable.Update(0.5f);

        Assert.Equal(start + new Vector3(0f, 0.5f, 0f), pickable.Position);
        Assert.Equal(new Vector3(0f, 6f, 0f), pickable.Velocity);
        Assert.Equal(target, pickable.FlyToPosition);
    }

    [Fact]
    public void StuckPickableWaitsForItsTipSectionBeforeDetaching() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        Vector3 start = new(5.5f, 15.75f, 5.5f);
        Matrix stuckMatrix = Matrix.CreateTranslation(new Vector3(5.5f, 16.25f, 5.5f));
        Pickable pickable = fixture.CreatePickable(start, Vector3.Zero);
        pickable.StuckMatrix = stuckMatrix;

        pickable.Update(0.1f);

        Assert.Equal(stuckMatrix, pickable.StuckMatrix);

        fixture.Column.ResidentSectionMask = 3;
        pickable.Update(0.1f);

        Assert.Null(pickable.StuckMatrix);
    }

    [Fact]
    public void StuckPickableWithVelocityWaitsForItsMovementSection() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        Vector3 start = new(5.5f, 15.75f, 5.5f);
        Matrix stuckMatrix = Matrix.CreateTranslation(start);
        fixture.Terrain.SetCellValueFast(5, 15, 5, 1);
        Pickable pickable = fixture.CreatePickable(start, Vector3.UnitY);
        pickable.StuckMatrix = stuckMatrix;

        pickable.Update(0.5f);

        Assert.Equal(start, pickable.Position);
        Assert.Equal(stuckMatrix, pickable.StuckMatrix);
        Assert.Equal(Vector3.UnitY, pickable.Velocity);

        fixture.Column.ResidentSectionMask = 3;
        pickable.Update(0.5f);

        Assert.Equal(start + new Vector3(0f, 0.5f, 0f), pickable.Position);
        Assert.Equal(stuckMatrix, pickable.StuckMatrix);
    }

    [Fact]
    public void EmbeddedPickableWaitsForMovementBeyondItsRecoverySearch() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        Vector3 start = new(5.5f, 8.5f, 5.5f);
        Vector3 velocity = new(0f, 16f, 0f);
        fixture.Terrain.SetCellValueFast(5, 8, 5, 1);
        Pickable pickable = fixture.CreatePickable(start, velocity);

        pickable.Update(0.5f);

        Assert.Equal(start, pickable.Position);
        Assert.Equal(velocity, pickable.Velocity);
        Assert.Null(pickable.FlyToPosition);
        Assert.False(pickable.ToRemove);

        fixture.Column.ResidentSectionMask = 3;
        pickable.Update(0.5f);

        Assert.Equal(start + velocity * 0.5f, pickable.Position);
        Assert.Equal(new Vector3(4.5f, 8.5f, 5.5f), pickable.FlyToPosition);
        Assert.False(pickable.ToRemove);
    }

    [Fact]
    public void PickableExpiresWhileItsSectionIsMissing() {
        using Fixture fixture = new();
        fixture.Project.RegisterSubsystem(new SubsystemPickables {
            m_subsystemGameInfo = new SubsystemGameInfo { TotalElapsedGameTime = 2 }
        });
        Pickable pickable = fixture.CreatePickable(new Vector3(5.5f, 15.75f, 5.5f), Vector3.Zero);
        pickable.MaxTimeExist = 1;

        pickable.Update(0.1f);

        Assert.True(pickable.ToRemove);
    }

    [Fact]
    public void PickableUsesItsWorldRegistryWhenAnotherRegistryIsActive() {
        using Fixture fixture = new();
        fixture.Column.ResidentSectionMask = 1;
        fixture.Terrain.SetCellValueFast(5, 15, 5, Terrain.MakeBlockValue(1));
        Vector3 position = new(5.5f, 14.5f, 5.5f);
        Pickable pickable = fixture.CreatePickable(position, 4 * Vector3.UnitY);
        using BlockRegistryFixture otherRegistry = BlockRegistryFixture.Install();

        pickable.Update(0.25f);

        Assert.Equal(position, pickable.Position);
        Assert.True(pickable.Velocity.Y < 0);
    }

    sealed class TestAirBlock : AirBlock {
        public override bool IsCollidable_(long value) => false;
    }

    sealed class Fixture : IDisposable {
        readonly BlockRegistryFixture m_registry = BlockRegistryFixture.Install((BuiltInBlocks.Air, new TestAirBlock()), (1, new CubeBlock()));
        readonly TerrainUpdater m_updater;

        public Fixture() {
            Project = new BlockRegistryFixture.TestProject(BlockRegistry.Current);
            Column = Terrain.AllocateColumn(0, 0);
            Column.UsesLocalSectionStreaming = true;
            Project.RegisterSubsystem(new SubsystemGameInfo());
            Project.RegisterSubsystem(new SubsystemSky());
            Project.RegisterSubsystem(new SubsystemSeasons());
            Project.RegisterSubsystem(new SubsystemBlockBehaviors());
            Project.RegisterSubsystem((SubsystemAnimatedTextures)RuntimeHelpers.GetUninitializedObject(typeof(SubsystemAnimatedTextures)));
            SubsystemTerrain subsystemTerrain = new() { Terrain = Terrain };
            Project.RegisterSubsystem(subsystemTerrain);
            subsystemTerrain.BindDependencies();
            m_updater = new TerrainUpdater(subsystemTerrain);
            subsystemTerrain.TerrainUpdater = m_updater;
        }

        public Project Project { get; }
        public Terrain Terrain { get; } = new();
        public TerrainColumn Column { get; }

        public Pickable CreatePickable(Vector3 position, Vector3 velocity) => new() {
            Project = Project,
            CurrentTerrain = () => Terrain,
            Value = 1,
            Position = position,
            Velocity = velocity
        };

        public void Dispose() {
            m_updater.Dispose();
            Terrain.Dispose();
            m_registry.Dispose();
        }
    }
}
