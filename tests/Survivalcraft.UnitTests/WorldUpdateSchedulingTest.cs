#nullable enable

using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class WorldUpdateSchedulingTest {
    [Fact]
    public void RegistrationQueuedDuringRegistrationRunsOnTheNextStep() {
        SubsystemUpdate scheduler = new() { m_subsystemTime = new SubsystemTime() };
        TestUpdateable second = new();
        TestUpdateable first = new() { BeforeOrderRead = () => scheduler.AddUpdateable(second) };
        scheduler.AddUpdateable(first);

        scheduler.UpdateFixedStep(0.05f);
        Assert.Equal(1, first.Updates);
        Assert.Equal(0, second.Updates);

        scheduler.AddUpdateable(first);
        scheduler.UpdateFixedStep(0.05f);
        Assert.Equal(2, scheduler.UpdateablesCount);
        Assert.Equal(2, first.Updates);
        Assert.Equal(1, second.Updates);
    }

    [Fact]
    public void DelayedActionCanQueueAnotherActionForTheNextStep() {
        SubsystemTime worldTime = new();
        List<int> calls = [];
        worldTime.QueueGameTimeDelayedExecution(0, () => {
            calls.Add(1);
            worldTime.QueueGameTimeDelayedExecution(worldTime.GameTime, () => calls.Add(2));
        });

        worldTime.NextFixedFrame(0.05f);
        Assert.Equal([1], calls);
        worldTime.NextFixedFrame(0.05f);
        Assert.Equal([1, 2], calls);
    }

    [Fact]
    public void DelayedQueuePreservesRepeatedEquivalentActions() {
        SubsystemTime worldTime = new();
        int calls = 0;
        Action action = () => calls++;
        worldTime.QueueGameTimeDelayedExecution(0, action);
        worldTime.QueueGameTimeDelayedExecution(0, action);

        worldTime.NextFixedFrame(0.05f);

        Assert.Equal(2, calls);
    }

    [Fact]
    public void DelayedActionsRunByGameTimeThenEnqueueSequence() {
        SubsystemTime worldTime = new();
        List<int> calls = [];
        worldTime.QueueGameTimeDelayedExecution(2, () => calls.Add(2));
        worldTime.QueueGameTimeDelayedExecution(1, () => calls.Add(1));
        worldTime.QueueGameTimeDelayedExecution(2, () => calls.Add(22));

        worldTime.NextFixedFrame(3f);

        Assert.Equal([1, 2, 22], calls);
    }

    [Fact]
    public void PeriodicGameTimeEventRejectsNonPositivePeriod() {
        SubsystemTime worldTime = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => worldTime.PeriodicGameTimeEvent(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => worldTime.PeriodicGameTimeEvent(-1, 0));
    }

    [Fact]
    public void SleepSubstepsAdvanceSessionTimeOncePerFrame() {
        FrameSimulationTime worldTime = new();
        SubsystemUpdate scheduler = new() { m_subsystemTime = worldTime, UpdatesPerFrame = 20 };

        scheduler.Update(0.03125f);
        Assert.Equal(20, scheduler.UpdateTick);
        Assert.Equal(20, worldTime.Frames);
        Assert.Equal(0.03125, scheduler.ElapsedUpdateTime);
    }

    [Fact]
    public void FixedStageRunsOnceBeforePresentationAndAppliesChangesAtTheNextSimulationStep() {
        SubsystemUpdate scheduler = new() { m_subsystemTime = new FrameSimulationTime(), UpdatesPerFrame = 3 };
        List<string> calls = [];
        TestFixedUpdateable addedForNextStep = new(0f, dt => calls.Add("next"));
        TestFixedUpdateable first = new(-1f, dt => {
            Assert.Equal(1f / 60f, dt);
            Assert.Equal(1, scheduler.UpdateTick);
            calls.Add("first");
            scheduler.AddFixedUpdateable(addedForNextStep);
        });
        TestFixedUpdateable last = new(1f, dt => calls.Add("last"));
        scheduler.AddFixedUpdateable(last);
        scheduler.AddFixedUpdateable(first);
        scheduler.AddUpdateable(new PresentationUpdateable(() => calls.Add("presentation")));

        scheduler.Update(0.05f);

        Assert.Equal(3, scheduler.FixedUpdateTick);
        Assert.Equal(3, scheduler.UpdateTick);
        Assert.Equal([
            "first", "last", "first", "next", "last", "first", "next", "last",
            "presentation", "presentation", "presentation"
        ], calls);
    }

    [Fact]
    public void PauseDropsExistingBacklogAndManualStepUsesTheSameFixedCadence() {
        FrameSimulationTime worldTime = new();
        SubsystemUpdate scheduler = new() { m_subsystemTime = worldTime, UpdatesPerFrame = 1 };
        int steps = 0;
        scheduler.AddFixedUpdateable(new TestFixedUpdateable(0f, _ => steps++));

        scheduler.Update(0.0125f);
        Assert.Equal(0.75, scheduler.FixedUpdateInterpolationAlpha, 4);
        worldTime.GameTimeFactor = 0f;
        scheduler.Update(1f);
        Assert.Equal(1d, scheduler.FixedUpdateInterpolationAlpha);
        Assert.Equal(0, steps);

        worldTime.GameTimeFactor = 1f;
        scheduler.Update(0.01f);
        Assert.Equal(0, steps);
        Assert.Equal(1d, scheduler.FixedUpdateInterpolationAlpha);

        worldTime.GameTimeFactor = 0f;
        scheduler.Update(0.25f);
        scheduler.UpdateFixedStep(0.05f);
        Assert.Equal(3, steps);
        Assert.Equal(3, scheduler.FixedUpdateTick);
    }

    [Fact]
    public void SleepingDoesNotFeedAcceleratedElapsedTimeIntoFixedUpdates() {
        SleepingSimulationTime worldTime = new() {
            m_subsystemPlayers = new(),
            GameMenuDialogTimeFactor = 2f
        };
        SubsystemUpdate scheduler = new() { m_subsystemTime = worldTime, UpdatesPerFrame = 1 };
        worldTime.m_subsystemUpdate = scheduler;
        int steps = 0;
        scheduler.AddFixedUpdateable(new TestFixedUpdateable(0f, _ => steps++));

        scheduler.Update(0.10f);

        Assert.Equal(2f, worldTime.GameTimeFactor);
        Assert.Equal(0, steps);
        Assert.Equal(0, scheduler.FixedUpdateTick);
        Assert.Equal(TimeSpan.Zero, scheduler.DroppedFixedUpdateTime);
    }

    sealed class TestFixedUpdateable(float order, Action<float> update) : IFixedUpdateable {
        public float FixedUpdateOrder => order;

        public void UpdateFixed(float dt) => update(dt);
    }

    sealed class PresentationUpdateable(Action update) : IUpdateable {
        public UpdateOrder UpdateOrder => UpdateOrder.CreatureModels;

        public void Update(float dt) => update();
    }

    sealed class SleepingSimulationTime : SubsystemTime {
        public override bool IsAllPlayerLivingSleeping() => true;
    }

    sealed class FrameSimulationTime : SubsystemTime {
        public int Frames { get; private set; }

        public override void NextFrame() => Frames++;
    }

    sealed class TestUpdateable : IUpdateable {
        public Action? BeforeOrderRead { get; set; }
        public int Updates { get; private set; }

        public float FloatUpdateOrder {
            get {
                Action? action = BeforeOrderRead;
                BeforeOrderRead = null;
                action?.Invoke();
                return 0f;
            }
        }

        public void Update(float dt) => Updates++;
    }
}
