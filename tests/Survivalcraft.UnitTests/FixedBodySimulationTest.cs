using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Fixed body simulation", DisableParallelization = true)]
public sealed class FixedBodySimulationCollection { }

[Collection("Fixed body simulation")]
public sealed class FixedBodySimulationTest {
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(120)]
    public void FreeFallAndOneDirectMoveHaveTheSameTrajectoryAtDifferentRenderRates(int framesPerSecond) {
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        FrameSimulationTime worldTime = new();
        SubsystemUpdate scheduler = new() { m_subsystemTime = worldTime, UpdatesPerFrame = 1 };
        TestBody body = CreateBody(worldTime, terrain);
        scheduler.AddUpdateable(body);
        scheduler.AddFixedUpdateable(body);
        body.ApplyDirectMove(new Vector3(1, 0, 0));

        long previousTime = 0;
        for (int frame = 1; frame <= framesPerSecond; frame++) {
            long elapsed = frame * TimeSpan.TicksPerSecond / framesPerSecond;
            TimeSpan duration = TimeSpan.FromTicks(elapsed - previousTime);
            scheduler.Update((float)duration.TotalSeconds, duration);
            previousTime = elapsed;
        }

        Assert.Equal(60, scheduler.FixedUpdateTick);
        Assert.Equal(60, body.Updates);
        Assert.Equal(1f, body.Position.X, 4);
        Assert.Equal(94.9167f, body.Position.Y, 4);
        Assert.Equal(-10f, body.Velocity.Y, 4);
        Assert.Equal(Vector3.Zero, body.m_directMove);
        Assert.InRange(body.LargestDisplacement, 0.44f, 0.4501f);
    }

    [Fact]
    public void NetworkSessionKeepsTheFrameDrivenBodyAndLocalManualStepUsesFixedTiming() {
        using Terrain terrain = new();
        terrain.AllocateColumn(0, 0).State = TerrainColumnState.Valid;
        FrameSimulationTime worldTime = new();
        SubsystemUpdate scheduler = new() { m_subsystemTime = worldTime, UpdatesPerFrame = 1 };
        TestBody body = CreateBody(worldTime, terrain);
        scheduler.AddUpdateable(body);
        scheduler.AddFixedUpdateable(body);
        Func<bool> previousServer = NetworkManager.IsServerRunningFunc;
        try {
            NetworkManager.IsServerRunningFunc = static () => true;
            scheduler.Update(0.05f);
            Assert.Equal(1, body.Updates);

            NetworkManager.IsServerRunningFunc = static () => false;
            scheduler.UpdateFixedStep(0.05f);
            Assert.Equal(4, body.Updates);
        }
        finally {
            NetworkManager.IsServerRunningFunc = previousServer;
        }
    }

    static TestBody CreateBody(SubsystemTime worldTime, Terrain terrain) => new() {
        m_subsystemTime = worldTime,
        m_subsystemTerrain = new SubsystemTerrain { Terrain = terrain },
        Position = new Vector3(0, 100, 0),
        BoxSize = Vector3.One,
        IsGravityEnabled = true,
        BodyCollidable = false,
        TerrainCollidable = false
    };

    sealed class FrameSimulationTime : SubsystemTime {
        public override void NextFrame() => NextFixedFrame(0.05f);
    }

    sealed class TestBody : ComponentBody {
        public int Updates { get; private set; }
        public float LargestDisplacement { get; private set; }

        public override void Update(float dt) {
            Updates++;
            base.Update(dt);
        }

        public override void MoveToFreeSpace(float dt) { }

        public override void UpdateImmersionData() { }

        public override void MoveWithCollision(float dt, Vector3 move) {
            LargestDisplacement = Math.Max(LargestDisplacement, move.Length());
            Position += move;
        }
    }
}
