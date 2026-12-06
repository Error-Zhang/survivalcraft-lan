namespace Engine.Graphics;

public static partial class GLWrapper {
    public static IntPtr m_eglDisplay;
    public static IntPtr m_eglSurface;
    public static IntPtr m_eglContext;

    static void InitializeEglWindow(IntPtr windowHandle) {
        IntPtr config = ChooseEglConfig(Egl.WindowBit);
        m_eglSurface = Egl.CreateWindowSurface(m_eglDisplay, config, windowHandle, [Egl.None]);
        if (m_eglSurface == IntPtr.Zero) {
            throw new InvalidOperationException("eglCreateWindowSurface failed");
        }
        BindEglContext(config);
    }

    static IntPtr ChooseEglConfig(int surfaceType) {
        m_eglDisplay = Egl.GetDisplay(IntPtr.Zero);
        if (m_eglDisplay == IntPtr.Zero) {
            throw new InvalidOperationException("eglGetDisplay failed");
        }
        if (!Egl.Initialize(m_eglDisplay, out _, out _)) {
            throw new InvalidOperationException("eglInitialize failed");
        }
        int[] configAttributes = [
            Egl.RedSize, 8,
            Egl.GreenSize, 8,
            Egl.BlueSize, 8,
            Egl.AlphaSize, 8,
            Egl.DepthSize, 24,
            Egl.StencilSize, 8,
            Egl.SurfaceType, surfaceType,
            Egl.RenderableType, Egl.OpenglEs3Bit,
            Egl.None
        ];
        IntPtr[] configs = new IntPtr[1];
        if (!Egl.ChooseConfig(m_eglDisplay, configAttributes, configs, configs.Length, out int configCount)) {
            throw new InvalidOperationException("eglChooseConfig failed");
        }
        // EGL 在没有匹配配置时仍可能报告调用成功。
        if (configCount == 0 || configs[0] == IntPtr.Zero) {
            throw new InvalidOperationException("eglChooseConfig returned no matching configuration");
        }
        return configs[0];
    }

    static void BindEglContext(IntPtr config) {
        int[] contextAttributes = [Egl.ContextClientVersion, 3, Egl.None];
        m_eglContext = Egl.CreateContext(m_eglDisplay, config, IntPtr.Zero, contextAttributes);
        if (m_eglContext == IntPtr.Zero) {
            throw new InvalidOperationException("eglCreateContext failed");
        }
        if (!Egl.MakeCurrent(m_eglDisplay, m_eglSurface, m_eglSurface, m_eglContext)) {
            throw new InvalidOperationException("eglMakeCurrent failed");
        }
    }
}
