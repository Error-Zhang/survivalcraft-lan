using Silk.NET.OpenGLES;
using Silk.NET.Windowing;

namespace Engine.Graphics;

public static partial class GLWrapper {
    private static partial GL CreatePlatformContext() => GL.GetApi(Window.m_view);

    internal static partial void Present() => Window.m_view.SwapBuffers();
}
