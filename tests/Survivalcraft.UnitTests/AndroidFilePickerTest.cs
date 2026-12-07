using Engine.Platform;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class AndroidFilePickerTest {
    [Fact]
    public async Task ConcurrentRequestKeepsTheOriginalRequestAndLaunchesThroughTheHostDispatcher() {
        AndroidFilePicker picker = new();
        Queue<Action> ui = new();
        int launchCount = 0;
        Task<(Stream, string)> original = picker.Choose(ui.Enqueue, () => launchCount++);
        Task<(Stream, string)> rejected = picker.Choose(ui.Enqueue, () => launchCount++);

        await Assert.ThrowsAsync<InvalidOperationException>(() => rejected);
        Assert.False(original.IsCompleted);
        Assert.Equal(0, launchCount);
        Assert.Single(ui)();
        Assert.Equal(1, launchCount);

        using MemoryStream source = new([10, 20]);
        picker.Complete(() => (source, "world.scworld"));
        Assert.Equal((source, "world.scworld"), await original);
        Assert.True(source.CanRead);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DispatchOrLaunchFailureReleasesTheNextRequest(bool dispatchFails) {
        AndroidFilePicker picker = new();
        InvalidOperationException failure = new("找不到系统文件选择器。");
        Task<(Stream, string)> failed = picker.Choose(action => {
            if (dispatchFails) {
                throw failure;
            }
            action();
        }, () => throw failure);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => failed));

        Task<(Stream, string)> next = picker.Choose(static action => action(), static () => { });
        picker.Complete(static () => (null, null));
        Assert.Equal((null, null), await next);
    }

    [Fact]
    public async Task ClosingCompletesThePendingRequestAndSkipsLateLaunchAndResult() {
        AndroidFilePicker picker = new();
        Queue<Action> ui = new();
        int launchCount = 0;
        int readCount = 0;
        Task<(Stream, string)> pending = picker.Choose(ui.Enqueue, () => launchCount++);

        picker.Close();
        picker.Close();
        Assert.Single(ui)();
        picker.Complete(() => {
            readCount++;
            return (null, null);
        });

        Assert.Equal((null, null), await pending);
        Assert.Equal((null, null), await picker.Choose(ui.Enqueue, () => launchCount++));
        Assert.Equal(0, launchCount);
        Assert.Equal(0, readCount);
    }

    [Fact]
    public async Task ClosingWhileReadingDisposesTheStreamIfItCannotBeDelivered() {
        AndroidFilePicker picker = new();
        Task<(Stream, string)> pending = picker.Choose(static action => action(), static () => { });
        using MemoryStream opened = new([42]);
        picker.Complete(() => {
            picker.Close();
            return (opened, "late.scworld");
        });

        Assert.Equal((null, null), await pending);
        Assert.False(opened.CanRead);
    }
}
