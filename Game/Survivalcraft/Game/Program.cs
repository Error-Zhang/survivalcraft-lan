using System.Globalization;
using Engine.Input;
using Engine;
using Engine.Graphics;
using Engine.Platform;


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
        static bool m_firstFramePrepared;
        public static bool IsFirstFramePrepared => Volatile.Read(ref m_firstFramePrepared);
        public static event Action FirstFramePrepared;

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
            SystemLanguage ??= CultureInfo.CurrentUICulture.Name;
            if (string.IsNullOrEmpty(SystemLanguage)) {
                SystemLanguage = RegionInfo.CurrentRegion.DisplayName != "United States" ? "zh-CN" : "en-US";
            }
            //预加载
            Storage.Initialize();
            Window.HandleUri += HandleUriHandler;
            Window.Frame += FrameHandler;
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
                $"Survivalcraft starting up at {DateTime.Now}, GameVersion={VersionsManager.Version}, BuildConfiguration={VersionsManager.BuildConfiguration}, Platform={VersionsManager.PlatformString}, Storage.AvailableFreeSpace={Storage.FreeSpace / 1024 / 1024}MB, ApproximateScreenDpi={Window.ApproximateScreenDpi:0.0}, ApproxScreenInches={Window.ApproximateScreenInches:0.0}, ScreenResolution={Window.Size}, ProcessorsCount={Environment.ProcessorCount}, APIVersion={ModsManager.APIVersionString}, 64bit={Environment.Is64BitProcess}"
            );
            try {
                SettingsManager.Initialize();
                GameRuntimeServices.ConfigureApplicationFromSettings();
                ExternalContentManager.Initialize();
                MusicManager.Initialize();
                ScreensManager.Initialize();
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
            if (PlatformInfo.Current is PlatformKind.Windows or PlatformKind.Linux
                && Keyboard.IsKeyDownOnce(Key.F11)) {
                SettingsManager.WindowMode = SettingsManager.WindowMode == WindowMode.Fullscreen ? WindowMode.Resizable : WindowMode.Fullscreen;
                Mouse.m_lastMousePosition = null;
            }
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
                    GameScripts.Runtime?.Update();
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
                if (vrFrame) {
                    VrManager.EndFrame();
                    VrManager.Update();
                }
                if (!m_firstFramePrepared && LoadingScreen.m_isContentLoaded) {
                    Volatile.Write(ref m_firstFramePrepared, true);
                    FirstFramePrepared?.Invoke();
                }
            }
        }

        public static void FileDropHandler(List<(Stream stream, string fileName)> files) {
            if (ScreensManager.CurrentScreen is LoadingScreen) {
                return;
            }
            _ = ExternalContentManager.ImportExternalContentsAsync(files, true);
        }
    }
}



