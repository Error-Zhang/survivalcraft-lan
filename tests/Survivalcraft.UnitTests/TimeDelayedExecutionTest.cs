using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class TimeDelayedExecutionTest {
    static readonly Action<double, int> Execute = typeof(Time)
        .GetMethod("ExecuteDelayedActions", BindingFlags.Static | BindingFlags.NonPublic)!
        .CreateDelegate<Action<double, int>>();

    [Fact]
    public void ACallbackCanCancelLaterActionsAndReleaseTheirClosuresImmediately() {
        object owner = new();
        object controller = new();
        List<string> calls = [];
        WeakReference captured = EnqueueCapturedAction(owner);
        try {
            Time.QueueTimeDelayedExecution(1, () => {
                calls.Add("取消");
                Time.CancelDelayedExecutions(owner);
                GC.Collect();
                Assert.False(captured.IsAlive);
                Time.QueueFrameIndexDelayedExecution(10, () => calls.Add("新加入"), controller);
            }, controller);
            Time.QueueFrameIndexDelayedExecution(10, () => calls.Add("已取消"), owner);
            Time.QueueTimeDelayedExecution(1, () => calls.Add("已有定时"), controller);
            Time.QueueFrameIndexDelayedExecution(10, () => calls.Add("已有定帧"));

            Execute(1, 10);
            Assert.Equal(["取消", "已有定时", "已有定帧"], calls);

            Execute(2, 11);
            Assert.Equal(["取消", "已有定时", "已有定帧", "新加入"], calls);
        }
        finally {
            Time.CancelDelayedExecutions(controller);
            Time.CancelDelayedExecutions(owner);
        }
    }

    [Fact]
    public void BackgroundSchedulingAndCancellationRunOnlyOnTheFrameThread() {
        EqualOwner removedOwner = new("相同名字");
        EqualOwner retainedOwner = new("相同名字");
        object controlOwner = new();
        List<int> executionThreads = [];
        int frameThread = Environment.CurrentManagedThreadId;
        try {
            Time.QueueTimeDelayedExecution(4, () => {
                Task.Run(() => {
                    Time.CancelDelayedExecutions(removedOwner);
                    Time.QueueTimeDelayedExecution(4, () => executionThreads.Add(Environment.CurrentManagedThreadId), retainedOwner);
                }).WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            }, controlOwner);
            Time.QueueTimeDelayedExecution(4, () => executionThreads.Add(-1), removedOwner);
            Time.QueueFrameIndexDelayedExecution(40, () => executionThreads.Add(Environment.CurrentManagedThreadId), retainedOwner);

            Execute(4, 40);
            Assert.Equal([frameThread], executionThreads);

            Execute(5, 41);
            Assert.Equal([frameThread, frameThread], executionThreads);
        }
        finally {
            Time.CancelDelayedExecutions(removedOwner);
            Time.CancelDelayedExecutions(retainedOwner);
            Time.CancelDelayedExecutions(controlOwner);
        }
    }

    [Fact]
    public void CallbackFailureLeavesRemainingActionsInEnqueueOrder() {
        object owner = new();
        List<string> calls = [];
        InvalidOperationException failure = new("延时动作失败");
        try {
            Time.QueueTimeDelayedExecution(7, () => calls.Add("较早排入"), owner);
            Time.QueueTimeDelayedExecution(6, () => throw failure, owner);
            Time.QueueFrameIndexDelayedExecution(60, () => calls.Add("较晚排入"), owner);

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => Execute(6, 60)));
            Assert.Empty(calls);

            Execute(7, 61);
            Assert.Equal(["较早排入", "较晚排入"], calls);
        }
        finally {
            Time.CancelDelayedExecutions(owner);
        }
    }

    [Fact]
    public void WorldAndEntityRemovalCancelTheirEffectsAtDifferentLifetimes() {
        GameDatabase database = new(YamlGameDatabaseTest.BuildBuiltInDatabase());
        DatabaseObject template = new(database.ProjectTemplateType, "DelayedActionsWorld") { NestingParent = database.Database.Root };
        using Project project = new(database, new ProjectData(database, template, null), GameRuntimeServices.CreateForProject);
        Entity entity = new() { m_project = project, m_components = [] };
        project.AddEntity(entity);
        List<string> calls = [];

        GameRuntimeServices.QueueEntityRealTimeExecution(entity, 1, () => calls.Add("玩家在线"));
        GameRuntimeServices.QueueEntityRealTimeExecution(entity, 2, () => calls.Add("玩家离开"));
        Time.QueueTimeDelayedExecution(3, () => calls.Add("世界关闭"), owner: project);
        Execute(1, 0);
        Assert.Equal(["玩家在线"], calls);

        project.RemoveEntity(entity, disposeEntity: true);
        Execute(2, 0);
        project.Dispose();
        Execute(3, 0);
        Assert.Equal(["玩家在线"], calls);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference EnqueueCapturedAction(object owner) {
        object captured = new();
        Time.QueueFrameIndexDelayedExecution(int.MaxValue, () => GC.KeepAlive(captured), owner);
        return new WeakReference(captured);
    }

    sealed record EqualOwner(string Name);
}
