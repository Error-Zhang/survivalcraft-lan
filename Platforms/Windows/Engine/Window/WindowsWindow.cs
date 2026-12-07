using System.Diagnostics;
using System.Runtime.InteropServices;
using Engine.Graphics;
using Engine.Input;
using Silk.NET.GLFW;

namespace Engine;

public sealed partial class SilkWindowHost {
    WindowsTextComposition m_textComposition;

    partial void InitializeTextComposition() {
        try {
            m_textComposition = new WindowsTextComposition(Handle);
            TextComposition.SetBackend(m_textComposition);
        }
        catch (Exception exception) {
            Log.Warning($"无法初始化窗口输入法。{exception}");
        }
    }

    partial void DisposeTextComposition() {
        if (m_textComposition == null) {
            return;
        }
        TextComposition.SetBackend(null);
        m_textComposition.Dispose();
        m_textComposition = null;
    }

    public bool SupportsPresentationInterval(int interval) => interval <= 1 || !WindowsGraphicsContext.UsingAngle;

    void RunWindowsDesktop(int width, int height, WindowMode mode, string title) {
        WindowsGraphicsContext.BeginWindowAttempt();
        try {
            RunDesktopView(width, height, mode, title);
        }
        catch (GlfwException exception) when (CanFallbackToAngle(exception)) {
            Log.Warning($"Native OpenGL ES is not supported, falling back to ANGLE.\n{exception}");
            WindowsGraphicsContext.UsingAngle = true;
            RunDesktopView(width, height, mode, title);
        }
    }

    // 只在窗口创建阶段回退，运行中的图形错误交给既有异常处理。
    static bool CanFallbackToAngle(GlfwException exception) => !WindowsGraphicsContext.CreatedForWindow
        && !WindowsGraphicsContext.UsingAngle
        && exception.ErrorCode is ErrorCode.VersionUnavailable or ErrorCode.ApiUnavailable;

    static void ReportWindowsGlfwUnavailable(Exception exception) {
        const string message =
            "GLFW Window Platform is not applicable. Please install Microsoft Visual C++ Redistributable. Click \"OK\" to open download page.\nGLFW 窗口平台无法使用。请安装 Microsoft Visual C++ Redistributable，点击\"确定\"来打开下载页面。";
        const string downloadLink =
            "https://learn.microsoft.com/en-us/cpp/windows/latest-supported-vc-redist?view=msvc-170#latest-microsoft-visual-c-redistributable-version";
        Log.Error($"GLFW Window Platform is not applicable. Please install Microsoft Visual C++ Redistributable. GLFW 窗口平台无法使用。请安装 Microsoft Visual C++ Redistributable。\nDownload page 下载页: {downloadLink}\nException details: {exception}");
        new Thread(() => {
            if (MessageBox(IntPtr.Zero, message, null, 0x11u) == 1) {
                Process.Start(new ProcessStartInfo(downloadLink) { UseShellExecute = true });
            }
        }).Start();
    }

    static void ReportWindowsGraphicsUnavailable(GlfwException exception) {
        const string message =
            "Your graphics card driver does not support the graphics API used by the current program (the built-in ANGLE compatible mode has also failed). Please try updating your graphics card driver.\n你的显卡驱动不支持当前程序使用的图形API（已自动尝试内置 ANGLE 兼容模式仍失败），请尝试更新显卡驱动。";
        Log.Error($"{message}\n{exception}");
        new Thread(() => { MessageBox(IntPtr.Zero, message, null, 0x10u); }).Start();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);
}
