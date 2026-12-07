using System.Runtime.InteropServices;
using Silk.NET.OpenGLES;
using Silk.NET.Windowing;

namespace Engine.Graphics;

sealed class IosGraphicsContext : IGraphicsContext {
    static IntPtr m_glesLibrary;
    readonly IView m_view;

    public GL Api { get; }
    public int DefaultFramebuffer { get; }
    public int DefaultRenderbuffer { get; }

    public bool SupportsTextureLodParameters => false;

    public bool RequiresPackedDepthStencilExtension => true;

    internal IosGraphicsContext(IView view) {
        m_view = view;
        Api = GL.GetApi(GetGlesProcAddress);
        try {
            DefaultFramebuffer = Api.GetInteger((GLEnum)GetPName.DrawFramebufferBinding);
            DefaultRenderbuffer = Api.GetInteger((GLEnum)GetPName.RenderbufferBinding);
        }
        catch {
            Api.Dispose();
            throw;
        }
    }

    // PlayCover 进程里的 SDL 可能找到桌面 OpenGL，优先从 iOS OpenGLES 框架解析。
    IntPtr GetGlesProcAddress(string proc) {
        if (m_glesLibrary == IntPtr.Zero) {
            NativeLibrary.TryLoad("/System/Library/Frameworks/OpenGLES.framework/OpenGLES", out m_glesLibrary);
        }
        if (m_glesLibrary != IntPtr.Zero
            && NativeLibrary.TryGetExport(m_glesLibrary, proc, out IntPtr address)) {
            return address;
        }
        return m_view.GLContext?.GetProcAddress(proc) ?? IntPtr.Zero;
    }

    public void Present() => m_view.SwapBuffers();

    public void Dispose() => Api.Dispose();
}
