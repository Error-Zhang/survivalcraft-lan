using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

[CollectionDefinition("Engine dispatcher", DisableParallelization = true)]
public sealed class DispatcherCollection;

[Collection("Engine dispatcher")]
public sealed class DispatcherTest : IDisposable {
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public DispatcherTest() => Dispatcher.Initialize();

    public void Dispose() => Dispatcher.Shutdown();

    [Fact]
    public void MainThreadDispatchRunsInlineAndPropagatesExceptions() {
        int threadId = 0;
        Dispatcher.Dispatch(() => threadId = Environment.CurrentManagedThreadId);
        Assert.Equal(Environment.CurrentManagedThreadId, threadId);
        Assert.Equal(threadId, Dispatcher.MainThreadId);

        InvalidOperationException failure = new("主线程异常");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => Dispatcher.Dispatch(() => throw failure)));
    }

    [Fact]
    public void WorkerActionsKeepFifoOrderAndPumpOnlyTheCurrentBatch() {
        List<int> calls = [];
        OnWorker(() => {
            Dispatcher.Dispatch(() => {
                calls.Add(1);
                OnWorker(() => Dispatcher.Dispatch(() => calls.Add(4)));
                Dispatcher.ExecuteActionsOnCurrentThread();
                Dispatcher.Dispatch(() => calls.Add(2));
            });
            Dispatcher.Dispatch(() => calls.Add(3));
        });

        Dispatcher.ExecuteActionsOnCurrentThread();
        Assert.Equal([1, 2, 3], calls);
        Dispatcher.ExecuteActionsOnCurrentThread();
        Assert.Equal([1, 2, 3, 4], calls);
    }

    [Fact]
    public void SynchronousWorkerDispatchReceivesTheOriginalException() {
        InvalidOperationException failure = new("工作线程调度异常");
        Exception result = null;
        Thread waiter = new(() => {
            result = Record.Exception(() => Dispatcher.Dispatch(() => throw failure, waitUntilCompleted: true));
        }) { IsBackground = true };
        waiter.Start();

        Assert.True(SpinWait.SpinUntil(() => {
            Dispatcher.ExecuteActionsOnCurrentThread();
            return !waiter.IsAlive;
        }, Timeout));
        Assert.True(waiter.Join(Timeout));
        Assert.Same(failure, result);
    }

    [Fact]
    public void ShutdownReleasesAnEnqueuedWaiterAndClearsDroppedActions() {
        bool ran = false;
        Exception result = null;
        Thread waiter = new(() => {
            result = Record.Exception(() => Dispatcher.Dispatch(() => ran = true, waitUntilCompleted: true));
        }) { IsBackground = true };
        waiter.Start();
        try {
            Assert.True(SpinWait.SpinUntil(() => (waiter.ThreadState & ThreadState.WaitSleepJoin) != 0, Timeout));
        }
        finally {
            Dispatcher.Shutdown();
        }
        Assert.True(waiter.Join(Timeout));
        Assert.IsAssignableFrom<OperationCanceledException>(result);
        Assert.False(Dispatcher.TryDispatch(() => ran = true));
        Assert.Throws<OperationCanceledException>(() => Dispatcher.Dispatch(() => ran = true, waitUntilCompleted: true));

        Dispatcher.Initialize();
        Dispatcher.ExecuteActionsOnCurrentThread();
        Assert.False(ran);
    }

    [Fact]
    public void WorkerCannotBecomeMainThreadOrPumpMainThreadWork() {
        OnWorker(() => {
            Assert.Throws<InvalidOperationException>(Dispatcher.Initialize);
            Assert.Throws<InvalidOperationException>(Dispatcher.ExecuteActionsOnCurrentThread);
        });
    }

    static void OnWorker(Action action) {
        Exception failure = null;
        Thread worker = new(() => failure = Record.Exception(action)) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(Timeout));
        Assert.Null(failure);
    }
}
