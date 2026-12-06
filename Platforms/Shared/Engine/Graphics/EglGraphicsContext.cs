using Silk.NET.OpenGLES;

namespace Engine.Graphics;

sealed class EglGraphicsContext(GL api, nint display, nint surface, bool manualPresentation, bool supportsDebugOutput) : IGraphicsContext {
    public GL Api { get; } = api;

    public bool SupportsDebugOutput { get; } = supportsDebugOutput;

    internal static EglGraphicsContext CreateWindow(nint windowHandle, bool manualPresentation, bool supportsDebugOutput,
        Action configureBindings = null) {
        (nint display, nint config) = ChooseEglConfig(Egl.WindowBit);
        nint surface = Egl.CreateWindowSurface(display, config, windowHandle, [Egl.None]);
        if (surface == 0) {
            throw new InvalidOperationException("eglCreateWindowSurface failed");
        }
        BindEglContext(display, surface, config);
        configureBindings?.Invoke();
        return new EglGraphicsContext(GL.GetApi(Egl.GetProcAddress), display, surface, manualPresentation, supportsDebugOutput);
    }

    internal static EglGraphicsContext CreateHeadless(int width, int height) {
        (nint display, nint config) = ChooseEglConfig(Egl.PbufferBit);
        int[] attributes = [Egl.Width, width, Egl.Height, height, Egl.None];
        nint surface = Egl.CreatePbufferSurface(display, config, attributes);
        if (surface == 0) {
            throw new InvalidOperationException("eglCreatePbufferSurface failed");
        }
        BindEglContext(display, surface, config);
        return new EglGraphicsContext(GL.GetApi(Egl.GetProcAddress), display, surface, manualPresentation: false, supportsDebugOutput: true);
    }

    static (nint Display, nint Config) ChooseEglConfig(int surfaceType) {
        nint display = Egl.GetDisplay(0);
        if (display == 0) {
            throw new InvalidOperationException("eglGetDisplay failed");
        }
        if (!Egl.Initialize(display, out _, out _)) {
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
        if (!Egl.ChooseConfig(display, configAttributes, configs, configs.Length, out int configCount)) {
            throw new InvalidOperationException("eglChooseConfig failed");
        }
        // EGL 在没有匹配配置时仍可能报告调用成功。
        if (configCount == 0 || configs[0] == IntPtr.Zero) {
            throw new InvalidOperationException("eglChooseConfig returned no matching configuration");
        }
        return (display, configs[0]);
    }

    static void BindEglContext(nint display, nint surface, nint config) {
        int[] contextAttributes = [Egl.ContextClientVersion, 3, Egl.None];
        nint context = Egl.CreateContext(display, config, 0, contextAttributes);
        if (context == 0) {
            throw new InvalidOperationException("eglCreateContext failed");
        }
        if (!Egl.MakeCurrent(display, surface, surface, context)) {
            throw new InvalidOperationException("eglMakeCurrent failed");
        }
    }

    public void Present() {
        if (manualPresentation) {
            Egl.SwapBuffers(display, surface);
        }
    }

    public void SetSwapInterval(int interval) {
        if (manualPresentation) {
            Egl.SwapInterval(display, interval);
        }
    }

    // 当前 EGL 宿主沿用原生上下文的进程生命周期。
    public void Dispose() => Api.Dispose();
}
