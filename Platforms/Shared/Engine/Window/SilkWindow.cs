using Engine.Graphics;
using Silk.NET.Core.Contexts;
using Silk.NET.Maths;
using Silk.NET.Windowing;

namespace Engine;

public static partial class Window {
    public static IView m_view;

    static WindowMetrics GetPlatformMetrics() {
        VerifyWindowOpened();
        return new WindowMetrics(
            new Point2(m_view.Size.X, m_view.Size.Y),
            new Point2(m_view.FramebufferSize.X, m_view.FramebufferSize.Y)
        );
    }

    static void SetPlatformLogicalSize(Point2 size) {
#if !MOBILE
        if (IsWindowOpened()) {
            m_gameWindow.Size = new Vector2D<int>(size.X, size.Y);
        }
#endif
    }

    static nint GetPlatformHandle() {
        INativeWindow native = m_view.Native;
        if (native != null) {
            NativeWindowFlags kind = native.Kind;
            if (kind.HasFlag(NativeWindowFlags.Win32)) {
                return native.Win32?.Hwnd ?? nint.Zero;
            }
            if (kind.HasFlag(NativeWindowFlags.Android)) {
                return native.Android?.Window ?? nint.Zero;
            }
            if (kind.HasFlag(NativeWindowFlags.X11)) {
                return (nint)(native.X11?.Window.ToUInt64() ?? 0UL);
            }
            if (kind.HasFlag(NativeWindowFlags.Wayland)) {
                return native.Wayland?.Surface ?? nint.Zero;
            }
        }
        return 0;
    }

    static bool IsWindowOpened() => m_view != null;

    static void OnViewResize(Vector2D<int> _) => ResizeHandler();

    static void SubscribeToEvents() {
        m_view.FocusChanged += FocusedChangedHandler;
        m_view.Closing += ClosedHandler;
        m_view.Resize += OnViewResize;
        m_view.Render += RenderFrameHandler;
#if !MOBILE
        m_gameWindow.FileDrop += FileDropHandler;
#endif
    }

    static void UnsubscribeFromEvents() {
        m_view.FocusChanged -= FocusedChangedHandler;
        m_view.Closing -= ClosedHandler;
        m_view.Resize -= OnViewResize;
        m_view.Render -= RenderFrameHandler;
#if !MOBILE
        m_gameWindow.FileDrop -= FileDropHandler;
#endif
    }

#if MOBILE
    static bool m_mobileWindowingConfigured;

    public const string WindowingLibrary = "Silk.NET.Windowing.Sdl";
#endif

#if MOBILE
    static void RunMobile() {
        if (!m_mobileWindowingConfigured) {
            Silk.NET.Windowing.Window.ShouldLoadFirstPartyPlatforms(false);
            Silk.NET.Windowing.Window.TryAdd(WindowingLibrary);
            m_mobileWindowingConfigured = true;
        }
#if ANDROID
        CreateAndroidView();
        PrepareViewForRun(() => new SilkGraphicsContext(m_view));
#elif IOS
        // SDL 在 iOS 未实现 GL_SetSwapInterval，关闭 Silk 的上下文控制后由引擎交换缓冲区。
        GraphicsAPI api = new(ContextAPI.OpenGLES, ContextProfile.Core, ContextFlags.Default, new APIVersion(3, 0));
        ViewOptions options = ViewOptions.Default with { API = api, IsContextControlDisabled = true };
        // SDL 默认允许所有方向。显式应用横屏设置，使其与 Info.plist 一致。
        Silk.NET.SDL.SdlProvider.SDL.Value.SetHint(Silk.NET.SDL.Sdl.HintOrientations, "LandscapeLeft LandscapeRight");
        m_view = Silk.NET.Windowing.Window.GetView(options);
        PrepareViewForRun(() => new IosGraphicsContext(m_view));
#endif
        try {
            m_view.Run();
        }
        catch (Exception exception) {
            Log.Error(exception);
            throw;
        }
        finally {
            DisposeViewAfterRun();
        }
    }
#endif

}