#pragma warning disable CA1416
using Android.Content;
using Android.OS;
using Android.Views;
using Engine.Graphics;
using Engine.Input;
using Org.Libsdl.App;
using Silk.NET.Windowing;

namespace Engine;

public static partial class Window {
    static int m_androidWindowCleanupStarted;

    public static EngineActivity Activity => EngineActivity.m_activity;

    public static SDLSurface m_surface;

    static void CreateAndroidView() {
#if DEBUG
        GraphicsAPI api = new(ContextAPI.OpenGLES, ContextProfile.Compatability, ContextFlags.Debug, new APIVersion(3, 2));
#else
        Activity.GetGlEsVersion(out int major, out int minor);
        GraphicsAPI api = new(ContextAPI.OpenGLES, new APIVersion(major, minor));
#endif
        Log.Information($"Android.OS.Build.Display: {Build.Display}");
        Log.Information($"Android.OS.Build.Device: {Build.Device}");
        Log.Information($"Android.OS.Build.Hardware: {Build.Hardware}");
        Log.Information($"Android.OS.Build.Manufacturer: {Build.Manufacturer}");
        Log.Information($"Android.OS.Build.Model: {Build.Model}");
        Log.Information($"Android.OS.Build.Product: {Build.Product}");
        Log.Information($"Android.OS.Build.Brand: {Build.Brand}");
        Log.Information($"Android.OS.Build.VERSION.SdkInt: {(int)Build.VERSION.SdkInt}");
        ViewOptions options = ViewOptions.Default with { API = api };
        m_view = Silk.NET.Windowing.Window.GetView(options);
        Activity.Paused += PausedHandler;
        Activity.Resumed += ResumedHandler;
        Activity.Destroyed += DestroyedHandler;
        Activity.NewIntent += NewIntentHandler;
    }

    static int GetAndroidRefreshRate() => Activity.GetScreenRefreshRate();

    static void FindAndroidSurface() {
        if (SDLActivity.ContentView is ViewGroup viewGroup
            && viewGroup.ChildCount >= 1
            && viewGroup.GetChildAt(0) is SDLSurface surface) {
            m_surface = surface;
        }
    }

    static void FinishAndroidActivity() {
        if (Build.VERSION.SdkInt >= (BuildVersionCodes)21) {
            Activity.FinishAndRemoveTask();
        }
        else {
            Activity.FinishAffinity();
        }
    }

    // 引擎关闭窗口和 Activity 销毁可分别在渲染线程和 UI 线程触发，清理只能执行一次。
    static bool TryBeginAndroidWindowCleanup() => Interlocked.Exchange(ref m_androidWindowCleanupStarted, 1) == 0;

    public static void PausedHandler() {
        if (m_state == State.Active) {
            m_state = State.Inactive;
            Keyboard.Clear();
            Deactivated?.Invoke();
        }
    }

    public static void ResumedHandler() {
        if (m_state == State.Inactive) {
            m_state = State.Active;
            Activity.EnableImmersiveMode();
            if ((m_swapInterval ?? 1) == 0) {
                Time.QueueFrameIndexDelayedExecution(10, () => GLWrapper.SetSwapInterval(0));
            }
            Activated?.Invoke();
        }
    }

    public static void DestroyedHandler() {
        if (!TryBeginAndroidWindowCleanup()) {
            return;
        }
        Dispatcher.BeginShutdown();
        try {
            NotifyWindowClosed();
        }
        finally {
            DisposeAll();
        }
    }

    public static void NewIntentHandler(Intent intent) {
        if (HandleUri != null
            && intent != null) {
            Uri uriFromIntent = GetUriFromIntent(intent);
            if (uriFromIntent != null) {
                HandleUri(uriFromIntent);
            }
        }
    }

    public static Uri GetUriFromIntent(Intent intent) {
        Uri result = null;
        if (!string.IsNullOrEmpty(intent.DataString)) {
            Uri.TryCreate(intent.DataString, UriKind.RelativeOrAbsolute, out result);
        }
        return result;
    }
}
