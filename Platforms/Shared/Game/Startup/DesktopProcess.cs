using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace Survivalcraft.Desktop;

internal static class DesktopProcess {
    internal static ProcessStartInfo Create() {
        string executable = Environment.ProcessPath
            ?? throw new InvalidOperationException("无法取得当前游戏进程的可执行文件路径。");
        ProcessStartInfo startInfo = new() {
            FileName = executable,
            WorkingDirectory = Environment.CurrentDirectory,
            UseShellExecute = false
        };
        if (Path.GetFileNameWithoutExtension(executable).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) {
            // 从 dotnet 启动时，子进程参数要先指向实际游戏宿主程序集。
            string entryAssembly = Assembly.GetEntryAssembly()?.Location;
            if (string.IsNullOrEmpty(entryAssembly)) {
                throw new InvalidOperationException("无法取得当前游戏宿主的程序集路径。");
            }
            startInfo.ArgumentList.Add(entryAssembly);
        }
        return startInfo;
    }

    internal static void Restart() {
        ProcessStartInfo startInfo = Create();
        startInfo.ArgumentList.Add("--wait");
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        Process.Start(startInfo)?.Dispose();
    }

    internal static void WaitForPreviousInstance(string previousId) {
        if (!int.TryParse(previousId, CultureInfo.InvariantCulture, out int processId)
            || processId <= 0 || processId == Environment.ProcessId) {
            return;
        }
        try {
            using Process previous = Process.GetProcessById(processId);
            previous.WaitForExit();
        }
        catch (ArgumentException) {
            // 旧进程可能已在新宿主启动前退出。
        }
    }
}
