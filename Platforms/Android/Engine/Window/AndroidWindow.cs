#pragma warning disable CA1416
using Android.Content;
using Android.OS;
using Android.Views;
using Engine.Graphics;
using Org.Libsdl.App;
using Silk.NET.Windowing;

namespace Engine;

public sealed partial class SilkWindowHost {
    EngineActivity m_activity;

    internal static SDLSurface Surface { get; private set; }

    void CreateAndroidView() {
        m_activity = EngineActivity.Current;
#if DEBUG
        GraphicsAPI api = new(ContextAPI.OpenGLES, ContextProfile.Compatability, ContextFlags.Debug, new APIVersion(3, 2));
#else
        m_activity.GetGlEsVersion(out int major, out int minor);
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
        m_activity.Paused += PausedHandler;
        m_activity.Resumed += ResumedHandler;
        m_activity.Destroyed += DestroyedHandler;
        m_activity.NewIntent += NewIntentHandler;
    }

    int GetAndroidRefreshRate() => m_activity.GetScreenRefreshRate();

    static void FindAndroidSurface() {
        if (SDLActivity.ContentView is ViewGroup viewGroup
            && viewGroup.ChildCount >= 1
            && viewGroup.GetChildAt(0) is SDLSurface surface) {
            Surface = surface;
        }
    }

    void FinishAndroidActivity() {
        if (Build.VERSION.SdkInt >= (BuildVersionCodes)21) {
            m_activity.FinishAndRemoveTask();
        }
        else {
            m_activity.FinishAffinity();
        }
    }

    void UnsubscribeAndroidEvents() {
        EngineActivity activity = m_activity;
        m_activity = null;
        Surface = null;
        if (activity != null) {
            activity.Paused -= PausedHandler;
            activity.Resumed -= ResumedHandler;
            activity.Destroyed -= DestroyedHandler;
            activity.NewIntent -= NewIntentHandler;
        }
    }

    void PausedHandler() => m_callbacks?.Suspend();

    void ResumedHandler() => m_callbacks?.Resume(RestoreAndroidWindow);

    void RestoreAndroidWindow() {
        m_activity?.EnableImmersiveMode();
        if ((m_swapInterval ?? 1) == 0) {
            Time.QueueFrameIndexDelayedExecution(10, () => m_graphicsContext?.SetSwapInterval(0));
        }
    }

    // Activity 和渲染线程都能收到退出通知，会话负责确保引擎的关闭回调只执行一次。
    void DestroyedHandler() => m_callbacks?.Close();

    void NewIntentHandler(Intent intent) {
        if (string.IsNullOrEmpty(intent?.DataString)) {
            return;
        }
        if (Uri.TryCreate(intent.DataString, UriKind.RelativeOrAbsolute, out Uri uri)) {
            m_callbacks?.NotifyUri(uri);
        }
    }
}
