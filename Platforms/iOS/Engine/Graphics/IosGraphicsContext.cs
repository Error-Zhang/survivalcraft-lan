using System.Runtime.InteropServices;
using Silk.NET.OpenGLES;
using Silk.NET.Windowing;

namespace Engine.Graphics;

public static partial class GLWrapper {
    static IntPtr m_glesLibrary;

    private static partial GL CreatePlatformContext() => GL.GetApi(GetGlesProcAddress);

    static partial void InitializePlatformFramebuffer() {
        m_mainFramebuffer = GL.GetInteger((GLEnum)GetPName.DrawFramebufferBinding);
        m_mainDepthbuffer = GL.GetInteger((GLEnum)GetPName.RenderbufferBinding);
        m_mainColorbuffer = GL.GetInteger(GLEnum.ColorAttachment0);
    }

    // PlayCover 进程里的 SDL 可能找到桌面 OpenGL，优先从 iOS OpenGLES 框架解析。
    static IntPtr GetGlesProcAddress(string proc) {
        if (m_glesLibrary == IntPtr.Zero) {
            NativeLibrary.TryLoad("/System/Library/Frameworks/OpenGLES.framework/OpenGLES", out m_glesLibrary);
        }
        if (m_glesLibrary != IntPtr.Zero
            && NativeLibrary.TryGetExport(m_glesLibrary, proc, out IntPtr address)) {
            return address;
        }
        return Window.m_view.GLContext?.GetProcAddress(proc) ?? IntPtr.Zero;
    }

    internal static partial void Present() => Window.m_view.SwapBuffers();
}
