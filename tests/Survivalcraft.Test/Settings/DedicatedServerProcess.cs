using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Xunit;

namespace Survivalcraft.Test;

internal sealed class DedicatedServerProcess : IDisposable {
    private static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(45);
    private readonly ConcurrentQueue<string> messages = new();
    private readonly Process process;

    private DedicatedServerProcess(Process process) {
        this.process = process;
    }

    public int Port { get; private set; }

    public static async Task<DedicatedServerProcess> StartAsync(string dataDirectory, string worldName) {
        string runtime = Path.Combine(AppContext.BaseDirectory, "DedicatedHost");
        string assembly = Path.Combine(runtime, "Survivalcraft.DedicatedServer.dll");
        Assert.True(File.Exists(assembly), $"Missing dedicated server assembly at {assembly}.");
        ProcessStartInfo info = new(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet") {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = runtime
        };
        foreach (string argument in new[] { assembly, "--data-dir", dataDirectory, "--world", worldName, "--listen-address", "127.0.0.1", "--port", "0" }) {
            info.ArgumentList.Add(argument);
        }

        Process process = Process.Start(info) ?? throw new InvalidOperationException("Failed to start the dedicated server.");
        DedicatedServerProcess server = new(process);
        TaskCompletionSource<int> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        process.OutputDataReceived += (_, args) => {
            if (args.Data is not string line) {
                return;
            }
            server.messages.Enqueue(line);
            if (line.StartsWith("READY ", StringComparison.Ordinal)
                && int.TryParse(line.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int port)
                && port is > 0 and <= 65535) {
                ready.TrySetResult(port);
            }
        };
        process.ErrorDataReceived += (_, args) => {
            if (args.Data is string line) {
                server.messages.Enqueue(line);
            }
        };
        try {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await Task.WhenAny(ready.Task, process.WaitForExitAsync()).WaitAsync(ProcessTimeout);
            Assert.True(ready.Task.IsCompletedSuccessfully && !process.HasExited, $"Dedicated server did not start.{Environment.NewLine}{server.ReadLog()}");
            server.Port = await ready.Task;
            return server;
        }
        catch (TimeoutException error) {
            server.Dispose();
            throw new TimeoutException($"Dedicated server did not report readiness.{Environment.NewLine}{server.ReadLog()}", error);
        }
        catch {
            server.Dispose();
            throw;
        }
    }

    public async Task StopAsync() {
        await process.StandardInput.WriteLineAsync("stop");
        await process.StandardInput.FlushAsync();
        await process.WaitForExitAsync().WaitAsync(ProcessTimeout);
        Assert.True(process.ExitCode == 0, $"Dedicated server failed to stop.{Environment.NewLine}{ReadLog()}");
    }

    public string ReadLog() {
        string[] lines = messages.ToArray();
        return string.Join(Environment.NewLine, lines.Length <= 160
            ? lines
            : lines.Take(40).Append("…").Concat(lines.TakeLast(120)));
    }

    public void Dispose() {
        try {
            if (!process.HasExited) {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(10_000);
            }
        }
        finally {
            process.Dispose();
        }
    }
}
