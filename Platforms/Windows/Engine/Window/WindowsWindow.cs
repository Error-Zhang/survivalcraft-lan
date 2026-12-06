using System.Diagnostics;
using System.Runtime.InteropServices;
using Engine.Graphics;
using Silk.NET.GLFW;

namespace Engine;

public static partial class Window {
    static void RunWindowsDesktop(int width, int height, WindowMode mode, string title) {
        GLWrapper.LoadAngleMarker();
        try {
            RunDesktopView(width, height, mode, title);
        }
        catch (GlfwException exception) when (CanFallbackToAngle(exception)) {
            Log.Warning($"Native OpenGL ES is not supported, falling back to ANGLE.\n{exception}");
            GLWrapper.UsingAngle = true;
            DisposeFailedView();
            RunDesktopView(width, height, mode, title);
        }
    }

    // 只在窗口创建阶段回退，运行中的图形错误交给既有异常处理。
    static bool CanFallbackToAngle(GlfwException exception) => GLWrapper.GL == null
        && !GLWrapper.UsingAngle
        && exception.ErrorCode is ErrorCode.VersionUnavailable or ErrorCode.ApiUnavailable;

    static void DisposeFailedView() {
        GLWrapper.GL?.Dispose();
        GLWrapper.GL = null;
        try {
            m_view?.Dispose();
        }
        catch (Exception exception) {
            Log.Error($"Error disposing view: {exception}");
        }
        m_view = null;
        m_gameWindow = null;
        m_state = State.Uncreated;
        m_swapInterval = null;
    }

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
