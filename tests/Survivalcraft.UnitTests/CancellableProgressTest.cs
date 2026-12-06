using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class CancellableProgressTest {
    [Fact]
    public void CancelNotifiesEachRegistrationOnce() {
        using CancellableProgress progress = new();
        int calls = 0;
        using CancellationTokenRegistration registration = progress.CancellationToken.Register(() => {
            calls++;
            progress.Cancel();
        });

        progress.Cancel();
        progress.Cancel();

        Assert.True(progress.CancellationToken.IsCancellationRequested);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DisposingDuringCancellationReleasesTheSourceAfterCallbacksReturn() {
        using CancellableProgress progress = new();
        using ManualResetEventSlim release = new();
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var handle = progress.CancellationToken.WaitHandle.SafeWaitHandle;
        using CancellationTokenRegistration registration = progress.CancellationToken.Register(() => {
            callbackStarted.SetResult();
            release.Wait(TimeSpan.FromSeconds(5));
        });

        Task cancellation = Task.Run(progress.Cancel);
        try {
            await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            progress.Dispose();
            Assert.False(handle.IsClosed);
        }
        finally {
            release.Set();
            await cancellation;
        }

        Assert.True(handle.IsClosed);
        progress.Cancel();
    }

    [Fact]
    public async Task UploadContentReportsRemainingBytesAndLeavesTheStreamOpen() {
        using CancellableProgress progress = new();
        using MemoryStream source = new([1, 2, 3]) { Position = 1 };
        using MemoryStream destination = new();
        using (WebManager.ProgressHttpContent content = new(source, progress)) {
            Assert.Equal(2L, content.Headers.ContentLength);
            await content.CopyToAsync(destination);
            await content.CopyToAsync(destination);
        }

        Assert.Equal(new byte[] { 2, 3, 2, 3 }, destination.ToArray());
        Assert.Equal(2f, progress.Total);
        Assert.Equal(2f, progress.Completed);
        Assert.True(source.CanRead);
    }

    [Fact]
    public async Task UploadContentCopiesWithoutAProgressObject() {
        using MemoryStream source = new([2, 3]);
        using MemoryStream destination = new();
        using WebManager.ProgressHttpContent content = new(source, null);

        await content.CopyToAsync(destination);

        Assert.Equal(new byte[] { 2, 3 }, destination.ToArray());
    }
}
