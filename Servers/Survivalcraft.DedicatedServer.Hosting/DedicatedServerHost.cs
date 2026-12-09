using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Engine;
using Engine.Platform;

namespace Survivalcraft.DedicatedServer.Hosting;

/// <summary>
/// 承载专用服务器进程生命周期的无窗口宿主。
/// </summary>
public sealed class DedicatedServerHost(DedicatedServerOptions options) {
    public int Run<TSession>(
        Func<TSession> startSession,
        Func<TSession, int> getPort,
        Action<TSession, float> tick,
        Action? configureRuntime = null)
        where TSession : IDisposable {
        ArgumentNullException.ThrowIfNull(startSession);
        ArgumentNullException.ThrowIfNull(getPort);
        ArgumentNullException.ThrowIfNull(tick);
        ArgumentNullException.ThrowIfNull(options);

        using FileStream directoryLock = AcquireDirectoryLock();
        configureRuntime?.Invoke();

        using CancellationTokenSource stop = new();
        bool usesPosixSignals = !PlatformInfo.IsWindowsFamily;
        using PosixSignalRegistration? sigint = usesPosixSignals
            ? PosixSignalRegistration.Create(PosixSignal.SIGINT, StopOnSignal)
            : null;
        using PosixSignalRegistration? sigterm = usesPosixSignals
            ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, StopOnSignal)
            : null;
        ConsoleCancelEventHandler stopOnInterrupt = (_, eventArgs) => {
            eventArgs.Cancel = true;
            stop.Cancel();
        };
        if (!usesPosixSignals) {
            Console.CancelKeyPress += stopOnInterrupt;
        }

        try {
            _ = Task.Run(() => ReadStopCommand(stop));
            using HeadlessFrameHost frameHost = new();
            TSession session = startSession();
            try {
                Console.WriteLine("READY " + getPort(session).ToString(CultureInfo.InvariantCulture));
                Console.Out.Flush();
                RunFrames(frameHost, session, tick, stop.Token);
            }
            finally {
                frameHost.BeginShutdown();
                session.Dispose();
            }
            return 0;
        }
        finally {
            if (!usesPosixSignals) {
                Console.CancelKeyPress -= stopOnInterrupt;
            }
            Log.Dispose();
        }

        void StopOnSignal(PosixSignalContext context) {
            context.Cancel = true;
            stop.Cancel();
        }
    }

    FileStream AcquireDirectoryLock() {
        Directory.CreateDirectory(options.DataDirectory);
        // 同一个数据目录里的世界、配置和归档只能由一个服务端进程持有。
        return File.Open(
            Path.Combine(options.DataDirectory, ".server.lock"),
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None);
    }

    static void RunFrames<TSession>(
        HeadlessFrameHost frameHost,
        TSession session,
        Action<TSession, float> tickSession,
        CancellationToken stop)
        where TSession : IDisposable {
        FixedStepClock clock = new(stepsPerSecond: 30, maxStepsPerFrame: 4, maxPendingSteps: 4);
        long previous = Stopwatch.GetTimestamp();
        void Tick() {
            while (!stop.IsCancellationRequested && clock.TryAdvanceStep()) {
                tickSession(session, (float)clock.StepSeconds);
            }
        }

        Action tick = Tick;
        while (!stop.IsCancellationRequested) {
            long now = Stopwatch.GetTimestamp();
            clock.BeginFrame(Stopwatch.GetElapsedTime(previous, now));
            previous = now;
            if (clock.PendingSteps > 0) {
                frameHost.RunFrame(tick);
            }

            double untilNextStep = clock.StepSeconds * (1d - clock.InterpolationAlpha)
                - Stopwatch.GetElapsedTime(now).TotalSeconds;
            if (untilNextStep > 0d) {
                stop.WaitHandle.WaitOne((int)Math.Ceiling(untilNextStep * 1000d));
            }
        }
    }

    static void ReadStopCommand(CancellationTokenSource stop) {
        try {
            while (Console.ReadLine() is string command) {
                if (command.Trim().Equals("stop", StringComparison.OrdinalIgnoreCase)) {
                    stop.Cancel();
                    return;
                }
            }
        }
        catch (Exception error) when (error is IOException or ObjectDisposedException) {
            // 服务管理器可能关闭标准输入，服务端仍由进程信号控制。
        }
    }
}
