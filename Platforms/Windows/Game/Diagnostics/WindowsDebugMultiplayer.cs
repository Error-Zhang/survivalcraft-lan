using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Engine;
using Game;
using Survivalcraft.Desktop;

namespace Survivalcraft.Windows;

internal sealed partial class WindowsDebugMultiplayer : IDebugMultiplayerHost, IDisposable {
    Process childProcess;
    EventWaitHandle readyEvent;
    RegisteredWaitHandle readyWait;
    bool readySignaled;
    bool disposed;

    public void Start(string worldDirectory, Action hostReady) {
        if (childProcess != null) {
            return;
        }
        string eventName = $"Survivalcraft.DebugMultiplayer.{Environment.ProcessId}.{Guid.NewGuid():N}";
        readyEvent = new EventWaitHandle(false, EventResetMode.ManualReset, eventName);
        try {
            ProcessStartInfo info = DesktopProcess.Create();
            info.ArgumentList.Add("--debug-host");
            info.ArgumentList.Add("--debug-world");
            info.ArgumentList.Add(worldDirectory);
            info.ArgumentList.Add("--debug-ready");
            info.ArgumentList.Add(eventName);
            childProcess = Process.Start(info)
                ?? throw new InvalidOperationException("无法启动联机调试宿主。");
            childProcess.Exited += OnChildExited;
            childProcess.EnableRaisingEvents = true;
            readyWait = ThreadPool.RegisterWaitForSingleObject(readyEvent, (_, timedOut) => {
                Dispatcher.Dispatch(() => {
                    if (disposed || !Window.IsCreated) {
                        return;
                    }
                    if (timedOut) {
                        Log.Error("联机调试宿主启动超时。");
                        Window.Close();
                        return;
                    }
                    hostReady?.Invoke();
                });
            }, null, TimeSpan.FromMinutes(2), executeOnlyOnce: true);
            Log.Information($"联机调试宿主已启动，进程 ID 为 {childProcess.Id}。");
        }
        catch {
            ReleaseChild();
            throw;
        }
    }

    public void SignalReady() {
        if (readySignaled || !Program.StartupParameters.TryGetValue("debug-ready", out string eventName)
            || string.IsNullOrWhiteSpace(eventName)) {
            return;
        }
        try {
            using EventWaitHandle signal = EventWaitHandle.OpenExisting(eventName);
            signal.Set();
            readySignaled = true;
            Log.Information("联机调试宿主已就绪。");
        }
        catch (Exception exception) {
            Log.Error($"无法通知联机调试客户端。{exception}");
        }
    }

    internal void HideWindow() => ShowWindow(Window.Handle, 0);

    void OnChildExited(object sender, EventArgs args) {
        Dispatcher.Dispatch(() => {
            if (!disposed && Window.IsCreated) {
                Window.Close();
            }
        });
    }

    void ReleaseChild() {
        readyWait?.Unregister(null);
        readyWait = null;
        readyEvent?.Dispose();
        readyEvent = null;
        if (childProcess == null) {
            return;
        }
        try {
            childProcess.Exited -= OnChildExited;
            if (!childProcess.HasExited) {
                childProcess.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exception) {
            Log.Warning($"无法停止联机调试宿主。{exception.Message}");
        }
        finally {
            childProcess.Dispose();
            childProcess = null;
        }
    }

    public void Dispose() {
        if (disposed) {
            return;
        }
        disposed = true;
        Window.Created -= HideWindow;
        ReleaseChild();
    }

    [LibraryImport("user32.dll")]
    private static partial int ShowWindow(nint hWnd, int command);
}
