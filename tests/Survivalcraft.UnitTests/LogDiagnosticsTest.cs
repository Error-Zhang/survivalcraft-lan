using System.Text;
using Engine;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class LogDiagnosticsTest {
    [Fact]
    public void SinkCanDetachFromItsCallbackWithoutInterruptingOtherReceivers() {
        string message = Guid.NewGuid().ToString();
        List<string> received = [];
        CallbackSink removing = null;
        removing = new CallbackSink(text => {
            if (text == message) {
                Log.RemoveLogSink(removing);
            }
        });
        CallbackSink receiver = new(text => {
            if (text == message) {
                received.Add(text);
            }
        });

        Log.AddLogSink(removing);
        Log.AddLogSink(receiver);
        try {
            Log.Information(message);
            Assert.Equal([message], received);
        }
        finally {
            Log.RemoveLogSink(removing);
            Log.RemoveLogSink(receiver);
        }
    }

    [Fact]
    public async Task ReregisteredSinkSerializesWithItsInFlightWrite() {
        string message = Guid.NewGuid().ToString();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        int active = 0;
        int overlapping = 0;
        CallbackSink sink = new(text => {
            if (text != message) {
                return;
            }
            if (Interlocked.Increment(ref active) != 1) {
                Interlocked.Exchange(ref overlapping, 1);
            }
            if (Interlocked.Increment(ref calls) == 1) {
                entered.TrySetResult();
                release.Wait(TimeSpan.FromSeconds(5));
            }
            Interlocked.Decrement(ref active);
        });

        Log.AddLogSink(sink);
        Task first = Task.Run(() => Log.Information(message));
        Task second = Task.CompletedTask;
        try {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Run(() => {
                Log.RemoveLogSink(sink);
                Log.AddLogSink(sink);
            }).WaitAsync(TimeSpan.FromSeconds(2));
            second = Task.Run(() => Log.Information(message));
            await Assert.ThrowsAsync<TimeoutException>(() => second.WaitAsync(TimeSpan.FromMilliseconds(75)));
            release.Set();
            await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(2, calls);
            Assert.Equal(0, overlapping);
        }
        finally {
            release.Set();
            Log.RemoveLogSink(sink);
            await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public void ExceptionIsDeliveredAsOneEntryWithItsInnerException() {
        string message = Guid.NewGuid().ToString();
        List<string> received = [];
        CallbackSink sink = new(text => {
            if (text.Contains(message, StringComparison.Ordinal)) {
                received.Add(text);
            }
        });
        Log.AddLogSink(sink);
        try {
            Log.Error(new InvalidOperationException(message, new ArgumentException("inner message")));
            Assert.Contains("inner message", Assert.Single(received));
        }
        finally {
            Log.RemoveLogSink(sink);
        }
    }

    [Fact]
    public void StreamSinkSupportsConcurrentWritesAndLeavesSelectedStreamsOpen() {
        using NonSeekableStream stream = new();
        using (StreamLogSink sink = new(stream, leaveOpen: true)) {
            Parallel.For(0, 100, id => sink.Log(LogType.Information, $"message {id}"));
        }

        Assert.True(stream.CanWrite);
        string[] lines = Encoding.UTF8.GetString(stream.ToArray()).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(100, lines.Length);
        Assert.Equal(100, lines.Select(line => line[(line.IndexOf("message", StringComparison.Ordinal))..]).Distinct().Count());
    }

    sealed class CallbackSink(Action<string> write) : ILogSink {
        public void Log(LogType type, string message) => write(message);
    }

    sealed class NonSeekableStream : MemoryStream {
        public override bool CanSeek => false;

        public override long Position {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }
    }
}
