using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Engine.Browser;
using Engine.Graphics;

namespace Engine;

internal sealed class BrowserWindowHost : IWindowHost {
    static BrowserWindowHost Instance { get; } = new();
    Window.HostCallbacks m_callbacks;

    internal static Window.HostCallbacks ActiveCallbacks => Instance.m_callbacks;

#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => Window.SetHost(Instance);
#pragma warning restore CA2255

    public bool IsWindowModeManagedByHost => true;

    public WindowMode Mode {
        get => InputBridge.IsFullscreen ? WindowMode.Fullscreen : WindowMode.Fixed;
        set {
            bool fullscreen = value == WindowMode.Fullscreen;
            if (InputBridge.IsFullscreen != fullscreen) {
                BrowserInterop.SetFullscreen(fullscreen);
            }
        }
    }

    public WindowMetrics Metrics => InputBridge.CanvasMetrics;
    public void SetLogicalSize(Point2 size) { }
    public nint Handle => 0;
    public bool CanSetTitle => true;

    public string Title {
        get => BrowserInterop.GetTitle();
        set => BrowserInterop.SetTitle(value);
    }

    public Point2 ScreenSize => Metrics.FramebufferSize;

    public Point2 Position {
        get => Point2.Zero;
        set { }
    }

    public int PresentationInterval {
        get => 1;
        set { }
    }

    public bool SupportsPresentationInterval(int interval) => interval == 1;

    public int ScreenRefreshRate => 60;

    public void Run(int width, int height, WindowMode mode, string title, Window.HostCallbacks callbacks) {
        m_callbacks = callbacks;
        try {
            Title = title;
            callbacks.Load(BrowserGraphicsContext.Create, InitializeInput, StartAnimationFrames);
        }
        catch {
            try {
                callbacks.ReleaseResources();
            }
            finally {
                m_callbacks = null;
                callbacks.Complete();
            }
            throw;
        }
    }

    static void InitializeInput() => BrowserInterop.Initialize(InputBridge.Initialize());

    static unsafe void StartAnimationFrames() =>
        Emscripten.RequestAnimationFrameLoop((delegate* unmanaged<double, nint, int>)&BrowserRenderFrameHandler, nint.Zero);

    [UnmanagedCallersOnly]
    public static int BrowserRenderFrameHandler(double time, nint userData) => ActiveCallbacks?.RenderFrame(time) == true ? 1 : 0;

    public void ReadInput() => InputBridge.BeforeFrame();

    public void Close(bool restart) {
        Window.HostCallbacks callbacks = m_callbacks;
        if (callbacks == null) {
            return;
        }

        try {
            try {
                callbacks.Close();
            }
            finally {
                callbacks.ReleaseResources();
            }
            if (restart) {
                BrowserInterop.Reload();
            }
            else {
                BrowserInterop.Close();
            }
        }
        finally {
            m_callbacks = null;
            callbacks.Complete();
        }
    }
}
