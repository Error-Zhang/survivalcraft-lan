#if ANDROID
using Android.Content;
using SC4Android;
#elif BROWSER
using System.Runtime.Versioning;
using Engine.Browser;
#else
using Engine.Input;
#endif
using System.Globalization;
using Engine;
using Engine.Graphics;
using Silk.NET.OpenGLES;


#if BROWSER
[assembly: SupportedOSPlatform("browser")]
#endif
namespace Game {
    public static partial class Program {
        public static double m_frameBeginTime;
        public static double m_cpuEndTime;
        public static List<Uri> m_urisToHandle = [];
        public static string SystemLanguage { get; set; }
        public static float LastFrameTime { get; set; }

        public static float LastCpuFrameTime { get; set; }

        public static Dictionary<string, string> StartupParameters = [];

        public static event Action<Uri> HandleUri;
#if ANDROID || BROWSER
        public static bool m_firstFramePrepared;
#endif

#if !ANDROID
        // ReSharper disable UnusedMember.Local
#if BROWSER
        //浏览器运行最小测试
        public static async Task Main2(string[] args) {
            Display.Initialize(BrowserGraphicsContext.Create, Window.Size);
            BrowserInterop.Initialize(InputBridge.Initialize());
            Display.Resize(Window.Size);
            unsafe {
                Emscripten.RequestAnimationFrameLoop((delegate* unmanaged<double, nint, int>)&Frame, nint.Zero);
            }
        }

        public static int Counter;
        [System.Runtime.InteropServices.UnmanagedCallersOnly]
        public static int Frame(double time, nint userData)
        {
            InputBridge.BeforeFrame();
            Display.Clear(Color.White);
            PrimitivesRenderer2D primitivesRenderer2D = new PrimitivesRenderer2D();
            FlatBatch2D flatBatch2D = primitivesRenderer2D.FlatBatch();
            Point2 size = Display.BackbufferSize;
            flatBatch2D.QueueLine(new Vector2(Counter, 0f), new Vector2(size.X - Counter, size.Y), 0f, Color.Black);
            primitivesRenderer2D.Flush();
            if (++Counter >= size.X) {
                Counter = 0;
            }
            return 1;
        }

        public static Task Main(string[] args) {
            EntryPoint();
            return Task.CompletedTask;
        }
#elif IOS
        static void Main(string[] args) => EntryPoint();
#endif
#endif // !ANDROID

        public static void DisableVrCameras() {
            if (GameManager.Project == null) return;
            SubsystemGameWidgets subsystemGameWidgets = GameManager.Project.FindSubsystem<SubsystemGameWidgets>(true);
            foreach (GameWidget gameWidget in subsystemGameWidgets.GameWidgets) {
                if (gameWidget.ActiveCamera is BasePerspectiveCamera camera) {
                    camera.Eye = null;
                }
            }
        }

        [STAThread]
        public static void EntryPoint() {
#if BROWSER
            SystemLanguage = BrowserInterop.GetLanguage();
#else
            SystemLanguage = CultureInfo.CurrentUICulture.Name;
#endif
#if ANDROID
            if (MainActivity.m_startupParameters != null) {
                foreach ((string key, string value) in MainActivity.m_startupParameters) {
                    StartupParameters.Add(key, value);
                }
            }
#endif
            if (string.IsNullOrEmpty(SystemLanguage)) {
                SystemLanguage = RegionInfo.CurrentRegion.DisplayName != "United States" ? "zh-CN" : "en-US";
            }
            //预加载
            Storage.Initialize();
            Window.HandleUri += HandleUriHandler;
            Window.Frame += FrameHandler;
#if ANDROID
            Window.ToRestart += ToRestartHandler;
#endif
            Window.FileDropped += FileDropHandler;
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
            string title = $"Survivalcraft {ModsManager.ShortGameVersion} - API {ModsManager.APIVersionString}";
            Log.AddLogSink(new GameLogSink());
#if DEBUG
            title = $"[DEBUG]{title}";
#endif
            Window.UnhandledException += delegate (UnhandledExceptionInfo e) {
                ExceptionManager.ReportExceptionToUser("Unhandled exception.", e.Exception);
                e.IsHandled = true;
            };
            Window.Run(0, 0, WindowMode.Resizable, title);
        }

        public static void HandleUriHandler(Uri uri) {
            m_urisToHandle.Add(uri);
        }

        public static void FrameHandler() {
            if (Time.FrameIndex < 0) {
                Display.Clear(Color.White, 1f);
            }
            else if (Time.FrameIndex == 0) {
                Display.Clear(Color.White, 1f);
                Initialize();
            }
            else {
                Run();
            }
        }

        public static void Initialize() {
            Log.Information(
                $"Survivalcraft starting up at {DateTime.Now}, GameVersion={VersionsManager.Version}, BuildConfiguration={VersionsManager.BuildConfiguration}, Platform={VersionsManager.PlatformString}, Storage.AvailableFreeSpace={Storage.FreeSpace / 1024 / 1024}MB, ApproximateScreenDpi={ScreenResolutionManager.ApproximateScreenDpi:0.0}, ApproxScreenInches={ScreenResolutionManager.ApproximateScreenInches:0.0}, ScreenResolution={Window.Size}, ProcessorsCount={Environment.ProcessorCount}, APIVersion={ModsManager.APIVersionString}, 64bit={Environment.Is64BitProcess}"
            );
            try {
                SettingsManager.Initialize();
                ExternalContentManager.Initialize();
                MusicManager.Initialize();
                ScreensManager.Initialize();
                NetworkManager.Initialize();
#if ANDROID
                VrManager.SetBackend(new Engine.VR.AndroidOpenXrVrBackend());
#endif
                VrManager.Initialize();
                Log.Information("Program Initialize Success");
            }
            catch (Exception e) {
                Log.Error(e.ToString());
            }
        }

        public static void Run() {
            LastFrameTime = (float)(Time.RealTime - m_frameBeginTime);
            LastCpuFrameTime = (float)(m_cpuEndTime - m_frameBeginTime);
            m_frameBeginTime = Time.RealTime;
            bool vrFrame = VrManager.IsVrStarted && VrManager.BeginFrame();
#if !MOBILE && !BROWSER
            if (Keyboard.IsKeyDownOnce(Key.F11)) {
                SettingsManager.WindowMode = SettingsManager.WindowMode == WindowMode.Fullscreen ? WindowMode.Resizable : WindowMode.Fullscreen;
                Mouse.m_lastMousePosition = null;
            }
#endif
            try {
                if (ExceptionManager.Error == null) {
                    foreach (Uri obj in m_urisToHandle) {
                        HandleUri?.Invoke(obj);
                    }
                    m_urisToHandle.Clear();
                    PerformanceManager.Update();
                    MotdManager.Update();
                    MusicManager.Update();
                    ScreensManager.Update();
                    DialogsManager.Update();
#if !IOS && !BROWSER
                    JsInterface.Update();
#endif
                    NetworkManager.Update();
                }
                else {
                    ExceptionManager.UpdateExceptionScreen();
                }
            }
            catch (Exception e) {
                //ModsManager.AddException(e);
                Log.Error($"Game Running Error! {e}");
                try {
                    ScreensManager.SwitchScreen("MainMenu");
                    ViewGameLogDialog dialog = new();
                    dialog.SetErrorHead(9, 10);
                    DialogsManager.ShowDialog(null, dialog);
                    GameManager.DisposeProject();
                }
                catch (Exception e3) {
                    Log.Error(e3);
                }
            }
            m_cpuEndTime = Time.RealTime;
            try {
                Display.RenderTarget = null;
                if (ExceptionManager.Error == null) {
                    if (LoadingScreen.m_isContentLoaded) {
                        ScreensManager.Draw();
                        PerformanceManager.Draw();
                        ScreenCaptureManager.Run();
                    }
                    else {
                        Display.Clear(Color.White, 1f);
                    }
                }
                else {
                    ExceptionManager.DrawExceptionScreen();
                }
            }
            catch (Exception e2) {
                if (GameManager.Project != null) {
                    GameManager.DisposeProject();
                }
                Log.Error(e2);
                ExceptionManager.ReportExceptionToUser(null, e2);
                ScreensManager.SwitchScreen("MainMenu");
            }
            finally {
#if ANDROID
                if (LoadingScreen.m_isContentLoaded) {
                    m_firstFramePrepared = true;
                }
#elif BROWSER
                if (!m_firstFramePrepared && LoadingScreen.m_isContentLoaded) {
                    m_firstFramePrepared = true;
                    BrowserInterop.FirstFramePrepared();
                }
#endif
                if (vrFrame) {
                    VrManager.EndFrame();
                    VrManager.Update();
                }
            }
        }

#if ANDROID
        public static void ToRestartHandler() {
#pragma warning disable CA1416
            Intent intent = new Intent(EngineActivity.Current, EngineActivity.Current.Class);
            intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTask);
            EngineActivity.Current.ApplicationContext.StartActivity(intent);
            Java.Lang.JavaSystem.Exit(0);
        }
#endif

        public static void FileDropHandler(List<(Stream stream, string fileName)> files) {
            if (ScreensManager.CurrentScreen is LoadingScreen) {
                return;
            }
            _ = ExternalContentManager.ImportExternalContentsAsync(files, true);
        }
    }
}



