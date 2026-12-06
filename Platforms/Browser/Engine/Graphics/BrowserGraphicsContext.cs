using Engine.Browser;
using Silk.NET.OpenGLES;

namespace Engine.Graphics;

public static partial class GLWrapper {
    private static partial GL CreatePlatformContext() {
        InitializeEglWindow(IntPtr.Zero);
        TrampolineFuncs.ApplyWorkaroundFixingInvocations();
        return GL.GetApi(Egl.GetProcAddress);
    }

    internal static partial void Present() { }
}
