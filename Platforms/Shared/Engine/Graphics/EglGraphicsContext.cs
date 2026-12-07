using Silk.NET.OpenGLES;

namespace Engine.Graphics;

sealed class EglGraphicsContext(nint display, bool manualPresentation, bool supportsDebugOutput,
    bool supportsTextureLodParameters) : IGraphicsContext {
    nint m_display = display;
    nint m_surface;
    nint m_context;

    public GL Api { get; private set; }

    public bool SupportsDebugOutput { get; } = supportsDebugOutput;

    public bool SupportsTextureLodParameters { get; } = supportsTextureLodParameters;

    internal static EglGraphicsContext CreateWindow(nint windowHandle, bool manualPresentation, bool supportsDebugOutput,
        bool supportsTextureLodParameters = true, Action configureBindings = null) =>
        Open(Egl.WindowBit, (display, config) => Egl.CreateWindowSurface(display, config, windowHandle, [Egl.None]),
            manualPresentation, supportsDebugOutput, supportsTextureLodParameters, configureBindings);

    internal static EglGraphicsContext CreateHeadless(int width, int height) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        int[] attributes = [Egl.Width, width, Egl.Height, height, Egl.None];
        return Open(Egl.PbufferBit, (display, config) => Egl.CreatePbufferSurface(display, config, attributes),
            manualPresentation: false, supportsDebugOutput: true);
    }

    static EglGraphicsContext Open(int surfaceType, Func<nint, nint, nint> createSurface, bool manualPresentation,
        bool supportsDebugOutput, bool supportsTextureLodParameters = true, Action configureBindings = null) {
        nint display = Egl.GetDisplay(0);
        if (display == 0) {
            throw EglFailure("eglGetDisplay");
        }
        if (!Egl.Initialize(display, out _, out _)) {
            throw EglFailure("eglInitialize");
        }

        EglGraphicsContext graphics = new(display, manualPresentation, supportsDebugOutput, supportsTextureLodParameters);
        try {
            nint config = ChooseEglConfig(display, surfaceType);
            graphics.m_surface = createSurface(display, config);
            if (graphics.m_surface == 0) {
                throw EglFailure(surfaceType == Egl.WindowBit ? "eglCreateWindowSurface" : "eglCreatePbufferSurface");
            }
            graphics.m_context = Egl.CreateContext(display, config, 0, [Egl.ContextClientVersion, 3, Egl.None]);
            if (graphics.m_context == 0) {
                throw EglFailure("eglCreateContext");
            }
            if (!Egl.MakeCurrent(display, graphics.m_surface, graphics.m_surface, graphics.m_context)) {
                throw EglFailure("eglMakeCurrent");
            }
            configureBindings?.Invoke();
            graphics.Api = GL.GetApi(Egl.GetProcAddress);
            return graphics;
        }
        catch {
            try {
                graphics.Dispose();
            }
            catch (Exception exception) {
                Log.Warning($"释放初始化失败的 EGL 上下文时出错。{exception}");
            }
            throw;
        }
    }

    static nint ChooseEglConfig(nint display, int surfaceType) {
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
        if (!Egl.ChooseConfig(display, configAttributes, configs, configs.Length, out int configCount)) {
            throw EglFailure("eglChooseConfig");
        }
        // EGL 在没有匹配配置时仍可能报告调用成功。
        if (configCount == 0 || configs[0] == IntPtr.Zero) {
            throw new InvalidOperationException("eglChooseConfig returned no matching configuration");
        }
        return configs[0];
    }

    public void Present() {
        if (manualPresentation) {
            Egl.SwapBuffers(m_display, m_surface);
        }
    }

    public void SetSwapInterval(int interval) {
        if (manualPresentation) {
            Egl.SwapInterval(m_display, interval);
        }
    }

    public void Dispose() {
        if (m_display == 0) {
            return;
        }

        nint display = m_display;
        nint surface = m_surface;
        nint context = m_context;
        m_display = m_surface = m_context = 0;
        try {
            Api?.Dispose();
        }
        finally {
            Api = null;
            // 在渲染线程解除绑定，之后释放本次会话取得的原生资源。
            if (context != 0) {
                if (Egl.GetCurrentContext() == context && !Egl.MakeCurrent(display, 0, 0, 0)) {
                    Log.Warning(EglFailure("eglMakeCurrent").Message);
                }
                if (!Egl.DestroyContext(display, context)) {
                    Log.Warning(EglFailure("eglDestroyContext").Message);
                }
            }
            if (surface != 0 && !Egl.DestroySurface(display, surface)) {
                Log.Warning(EglFailure("eglDestroySurface").Message);
            }
            if (!Egl.Terminate(display)) {
                Log.Warning(EglFailure("eglTerminate").Message);
            }
        }
    }

    static InvalidOperationException EglFailure(string operation) =>
        new($"{operation} 失败，EGL 错误码 0x{Egl.GetError():X}。");
}
