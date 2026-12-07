using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Engine;
using Engine.Platform;
using Game;

namespace Survivalcraft.DedicatedServer;

internal static class Program {
    static int Main(string[] args) {
        if (args is ["--help" or "-h"]) {
            Console.WriteLine("Survivalcraft.DedicatedServer [--world <name>] [--data-dir <path>] [--listen-address <ipv4>] [--port <0-65535>]");
            return 0;
        }

        try {
            return Run(DedicatedServerOptions.Parse(args));
        }
        catch (Exception error) {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    static int Run(DedicatedServerOptions options) {
        Directory.CreateDirectory(options.DataDirectory);
        // 同一个数据目录里的世界、配置和归档只能由一个服务端进程持有。
        using FileStream directoryLock = File.Open(Path.Combine(options.DataDirectory, ".server.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        StorageBackend.SetBackend(new DedicatedStorageBackend(options.DataDirectory));
        GameModStorage.Configure("data:", "data:/doc", discoverDynamicMods: false);

        using CancellationTokenSource stop = new();
        bool appliesUnixSignals = !PlatformInfo.IsWindowsFamily;
        using PosixSignalRegistration? sigint = appliesUnixSignals
            ? PosixSignalRegistration.Create(PosixSignal.SIGINT, StopOnSignal) : null;
        using PosixSignalRegistration? sigterm = appliesUnixSignals
            ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, StopOnSignal) : null;
        ConsoleCancelEventHandler stopOnInterrupt = (_, args) => {
            args.Cancel = true;
            stop.Cancel();
        };
        if (!appliesUnixSignals) {
            Console.CancelKeyPress += stopOnInterrupt;
        }
        try {
            _ = Task.Run(() => ReadStopCommand(stop));
            using HeadlessFrameHost host = new();
            DedicatedServerSession session = DedicatedServerSession.Start(options.World, options.ListenAddress, options.Port);
            try {
                Console.WriteLine("READY " + session.Port.ToString(CultureInfo.InvariantCulture));
                Console.Out.Flush();
                RunFrames(host, session, stop.Token);
            }
            finally {
                host.BeginShutdown();
                session.Dispose();
            }
            return 0;
        }
        finally {
            if (!appliesUnixSignals) {
                Console.CancelKeyPress -= stopOnInterrupt;
            }
            Log.Dispose();
        }

        void StopOnSignal(PosixSignalContext context) {
            context.Cancel = true;
            stop.Cancel();
        }
    }

    static void RunFrames(HeadlessFrameHost host, DedicatedServerSession session, CancellationToken stop) {
        FixedStepClock clock = new(stepsPerSecond: 30, maxStepsPerFrame: 4, maxPendingSteps: 4);
        long previous = Stopwatch.GetTimestamp();
        void Tick() {
            while (!stop.IsCancellationRequested && clock.TryAdvanceStep()) {
                session.Tick((float)clock.StepSeconds);
            }
        }

        Action tick = Tick;
        while (!stop.IsCancellationRequested) {
            long now = Stopwatch.GetTimestamp();
            clock.BeginFrame(Stopwatch.GetElapsedTime(previous, now));
            previous = now;
            if (clock.PendingSteps > 0) {
                host.RunFrame(tick);
            }

            double untilNextStep = clock.StepSeconds * (1d - clock.InterpolationAlpha) - Stopwatch.GetElapsedTime(now).TotalSeconds;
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

    sealed class DedicatedStorageBackend(string directory) : StorageBackend {
        protected override string GetDataDirectory(bool writeAccess) => directory;
    }
}
