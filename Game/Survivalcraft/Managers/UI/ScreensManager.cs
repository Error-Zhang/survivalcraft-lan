using Engine;
using Engine.Graphics;
using Engine.Input;

namespace Game {
    public static class ScreensManager {
        public class AnimationData {
            public Screen OldScreen;
            public Screen NewScreen;
            public float Factor;
            public float Speed;
            public object[] Parameters;
        }

        public static Dictionary<string, Screen> m_screens = [];
        public static AnimationData m_animationData;
        static readonly Queue<Action> m_pendingNavigation = [];
        static bool m_navigating;
        public static PrimitivesRenderer2D m_pr2 = new();
        public static PrimitivesRenderer3D m_pr3 = new();
        public static Random Random = new(0);
        public static RenderTarget2D m_uiRenderTarget;
        public static Vector3 m_vrQuadPosition;
        public static Matrix m_vrQuadMatrix;
        static bool m_vrQuadInitialized;
        public static float DebugUiScale = 1f;

        public static ContainerWidget RootWidget { get; set; }

        public static bool IsAnimating => m_animationData != null;

        public static Screen CurrentScreen { get; set; }

        /// <summary>
        ///     上一个Screen
        /// </summary>
        public static Screen PreviousScreen { get; set; }

        public static Stack<Screen> HistoryStack { get; } = [];

        public static Screen TopOfHistoryScreen => HistoryStack.TryPeek(out Screen screen) ? screen : null;

        public static float FinalUiScale { get; set; }

        public static T FindScreen<T>(string name) where T : Screen {
            m_screens.TryGetValue(name, out Screen value);
            return (T)value;
        }

        public static void AddScreen(string name, Screen screen) => m_screens.Add(name, screen);

        public static void SwitchScreen(string name, params object[] parameters) =>
            RunNavigation(() => SwitchScreenCore(name, parameters));

        public static void SwitchScreen(Screen screen, params object[] parameters) =>
            RunNavigation(() => SwitchScreenCore(screen, parameters));

        static void RunNavigation(Action operation) {
            if (m_navigating) {
                m_pendingNavigation.Enqueue(operation);
                return;
            }

            m_navigating = true;
            try {
                if (m_pendingNavigation.Count > 0) {
                    m_pendingNavigation.Enqueue(operation);
                    DrainPendingNavigation();
                }
                else {
                    operation();
                }
                DrainPendingNavigation();
            }
            catch {
                m_pendingNavigation.Clear();
                throw;
            }
            finally {
                m_navigating = false;
            }
        }

        static void DrainPendingNavigation() {
            // 只处理已排队的一批请求，连续跳转留到下一次推进，避免同一帧反复切屏。
            int count = m_pendingNavigation.Count;
            for (int index = 0; index < count; index++) {
                m_pendingNavigation.Dequeue()();
            }
        }

        static void SwitchScreenCore(string name, object[] parameters) =>
            SwitchScreenCore(string.IsNullOrEmpty(name) ? null : FindScreen<Screen>(name), parameters);

        static void SwitchScreenCore(Screen screen, object[] parameters) {
            ModsManager.HookAction(
                "OnSwitchScreen",
                loader => {
                    loader.OnSwitchScreen(ref screen, parameters);
                    return false;
                }
            );
            if (screen == CurrentScreen) {
                return;
            }
            if (screen == null) {
                throw new ArgumentNullException(nameof(screen));
            }
            if (m_animationData != null) {
                FinishAnimation();
            }
            m_animationData = new AnimationData {
                NewScreen = screen,
                OldScreen = CurrentScreen,
                Parameters = parameters,
                Speed = CurrentScreen == null ? float.MaxValue : 4f
            };
            if (CurrentScreen != null) {
                RootWidget.IsUpdateEnabled = false;
                CurrentScreen.Input.Clear();
            }
            PreviousScreen = CurrentScreen;
            if (screen == TopOfHistoryScreen) {
                HistoryStack.Pop();
            }
            else if (CurrentScreen != null) {
                HistoryStack.Push(CurrentScreen);
            }
            CurrentScreen = screen;
            RestoreMenuCursors();
            AdvanceAnimation();
            if (CurrentScreen != null) {
                Log.Verbose($"Entered screen \"{GetScreenName(CurrentScreen)}\"");
                UpdateTopBarMarginLeft();
            }
        }

        public static void GoBack(params object[] parameters) => SwitchScreen(TopOfHistoryScreen, parameters);

        /// <summary>
        /// 整表屏重建（语言切换 / 字体链热切换共用）：逐屏 Activator 重建以拾取新语言/新字体链；
        /// preserve 谓词命中的屏与 Activator 失败的屏原样保留（世界绑定的 GameScreen 经 Activator
        /// 重建=未加载世界的空壳，返回它即黑屏且无输入）。落点=重建前的当前屏（异常兜底
        /// fallbackScreenName）；历史栈倒序回推保持 底→顶 原序（[.. Stack] 展开是 LIFO 快照，
        /// 按快照原序回推=整栈倒置）。切换完成后释放被替换的实例，保留屏继续使用。
        /// </summary>
        public static void RebuildAllScreens(Predicate<Screen> preserve = null, string fallbackScreenName = "MainMenu") =>
            RunNavigation(() => RebuildAllScreensCore(preserve, fallbackScreenName));

        static void RebuildAllScreensCore(Predicate<Screen> preserve, string fallbackScreenName) {
            FinishAnimation();
            List<KeyValuePair<string, Screen>> oldScreens = [.. m_screens];
            Dictionary<string, Screen> newScreens = [];
            Dictionary<Screen, Screen> oldToNew = [];
            foreach (KeyValuePair<string, Screen> c in oldScreens) {
                Screen replacement = c.Value;
                if (preserve == null
                    || !preserve(c.Value)) {
                    try {
                        Type type = c.Value.GetType();
#pragma warning disable IL2072
                        replacement = (Screen)Activator.CreateInstance(type);
#pragma warning restore IL2072
                    }
                    catch (Exception ex) {
                        Log.Warning($"Recreating screen \"{c.Key}\" failed, keeping old instance: {ex.Message}");
                    }
                }
                newScreens.Add(c.Key, replacement);
                oldToNew[c.Value] = replacement;
            }
            // 落点名须在表替换前按旧实例捕获：GetScreenName 按 m_screens 值引用反查，
            // 替换后旧 CurrentScreen 已不在表中恒得空串
            string currentScreenName = GetScreenName(CurrentScreen);
            foreach (KeyValuePair<string, Screen> c in oldScreens) {
                m_screens[c.Key] = newScreens[c.Key];
            }
            Screen previousBeforeSwitch = PreviousScreen;
            SwitchScreenCore(string.IsNullOrEmpty(currentScreenName) ? fallbackScreenName : currentScreenName, []);
            FinishAnimation();
            Screen newPrevious = previousBeforeSwitch != null
                && oldToNew.TryGetValue(previousBeforeSwitch, out Screen mappedPrevious)
                    ? mappedPrevious
                    : FindScreen<Screen>(fallbackScreenName);
            if (newPrevious != CurrentScreen) {
                PreviousScreen = newPrevious;
            }
            List<Screen> history = [.. HistoryStack];
            HistoryStack.Clear();
            for (int i = history.Count - 1; i >= 0; i--) {
                Screen mapped = oldToNew.TryGetValue(history[i], out Screen replaced) ? replaced : history[i];
                // 重建的 SwitchScreen 恒把旧当前屏压入历史栈（切屏目标=新实例，永不命中
                // screen==TopOfHistoryScreen 的 Pop 分支），映射后该项=新当前屏的重复——
                // “当前屏不入历史栈”是 SwitchScreen 的不变量，命中即丢弃
                if (mapped == CurrentScreen) {
                    continue;
                }
                HistoryStack.Push(mapped);
            }
            foreach (KeyValuePair<string, Screen> c in oldScreens) {
                if (oldToNew[c.Value] == c.Value) {
                    continue; // 保留屏（preserve 命中/重建失败）生命周期延续，不 Dispose
                }
                try {
                    c.Value.Dispose();
                }
                catch (Exception ex) {
                    Log.Warning($"Disposing replaced screen \"{c.Key}\" failed: {ex.Message}");
                }
            }
        }

        /// <summary>
        ///     重启进程并在重启后直达指定屏。目标屏名持久化于 Settings.xml，
        ///     LoadingScreen 完成加载时经 ConsumeRestartReturnScreen 消费：目标屏
        ///     已注册则直达，否则照常进主菜单。screenName 为空或未注册时仅重启。
        /// </summary>
        public static void RestartGameToScreen(string screenName) {
            if (!string.IsNullOrEmpty(screenName) && m_screens.ContainsKey(screenName)) {
                SettingsManager.RestartReturnScreen = screenName;
                SettingsManager.SaveSettings();
            }
            Window.Restart();
        }

        /// <summary>
        ///     RestartGameToScreen 的"回到当前屏"便捷封装（重启确认回调等场景）。
        /// </summary>
        public static void RestartGameToCurrentScreen() => RestartGameToScreen(GetScreenName(CurrentScreen));

        /// <summary>
        ///     取走并清除重启直达目标，返回目标屏名；null 表示无目标或目标未注册
        ///     （如所属模组被卸载，落回主菜单）。LoadingScreen 完成加载时调用一次。
        /// </summary>
        public static string ConsumeRestartReturnScreen() {
            string screenName = SettingsManager.RestartReturnScreen;
            if (string.IsNullOrEmpty(screenName)) {
                return null;
            }
            SettingsManager.RestartReturnScreen = string.Empty;
            SettingsManager.SaveSettings();
            if (m_screens.ContainsKey(screenName)) {
                return screenName;
            }
            Log.Warning($"Restart return screen \"{screenName}\" is not registered, falling back to main menu.");
            return null;
        }

        public static void Initialize() {
            RootWidget = new CanvasWidget();
            RootWidget.WidgetsHierarchyInput = new WidgetInput();
            InitScreens();
            SwitchScreen("Loading");
            Window.DisplayCutoutInsetsChanged += (_, _) => UpdateTopBarMarginLeft();
        }

        public static void InitScreens() {
            LoadingScreen loadingScreen = new();
            AddScreen("Loading", loadingScreen);
        }

        public static void Update() {
            RestoreMenuCursors();
            UpdateAnimation();
            Widget.UpdateWidgetsHierarchy(RootWidget);
        }

        private static void RestoreMenuCursors() {
            if (CurrentScreen is not GameScreen) {
                RootWidget.Input.IsMouseCursorVisible = true;
                RootWidget.Input.IsPadCursorVisible = true;
                Mouse.IsMouseVisible = true;
            }
        }

        public static void Draw() {
            Utilities.Dispose(ref m_uiRenderTarget);

            if (VrManager.IsFrameActive && CurrentScreen is not GameScreen) {
                RenderVrMenu();
                if (!VrManager.HasCompanionWindow) {
                    return;
                }
            }
            LayoutAndDrawWidgets();
        }

        static void RenderVrMenu() {
            int vrW = VrManager.SwapchainWidth;
            int vrH = VrManager.SwapchainHeight;
            Point2 desktopSize = VrManager.HasCompanionWindow ? Display.BackbufferSize : new(1280, 720);
            float desktopAspect = (float)desktopSize.X / desktopSize.Y;
            float vrAspect = (float)vrW / vrH;
            int rtW, rtH;
            if (desktopAspect > vrAspect) {
                rtW = vrW;
                rtH = (int)MathF.Ceiling(vrW / desktopAspect);
            }
            else {
                rtH = vrH;
                rtW = (int)MathF.Ceiling(vrH * desktopAspect);
            }

            if (m_uiRenderTarget == null
                || m_uiRenderTarget.Width != rtW
                || m_uiRenderTarget.Height != rtH) {
                Utilities.Dispose(ref m_uiRenderTarget);
                m_uiRenderTarget = new RenderTarget2D(rtW, rtH, 1, ColorFormat.Rgba8888, DepthFormat.Depth24Stencil8);
            }

            Display.RenderTarget = m_uiRenderTarget;
            Display.Clear(Color.Transparent, 1f, 0);
            LayoutAndDrawWidgets();
            Display.RenderTarget = null;

            AnimateVrQuad();

            if (!m_vrQuadInitialized) return;

            VrManager.RenderToEyes((vrEye, eyeFrame) => {
                DrawVrBackground();
                DrawVrQuad();
                m_pr3.Flush(eyeFrame.ViewMatrix * eyeFrame.ProjectionMatrix);
            });
        }

        public static void UpdateAnimation() {
            if (!m_navigating && (m_animationData != null || m_pendingNavigation.Count > 0)) {
                RunNavigation(AdvanceAnimation);
            }
        }

        static void AdvanceAnimation() {
            AnimationData animation = m_animationData;
            if (animation == null) {
                return;
            }
            float previousFactor = animation.Factor;
            float delta = animation.Speed * MathUtils.Min(Time.FrameDuration, 0.1f);
            animation.Factor = MathUtils.Min(previousFactor + delta, 1f);
            if (animation.Factor < 0.5f) {
                if (animation.OldScreen != null) {
                    float opacity = 1f - 2f * animation.Factor;
                    animation.OldScreen.ColorTransform = new Color(opacity, opacity, opacity, opacity);
                    animation.OldScreen.RenderTransform = Matrix.Identity;
                }
            }
            else if (previousFactor < 0.5f) {
                SwapScreens(animation);
            }
            else if (animation.NewScreen != null) {
                float opacity = 2f * animation.Factor - 1f;
                animation.NewScreen.ColorTransform = new Color(opacity, opacity, opacity, opacity);
                animation.NewScreen.RenderTransform = Matrix.Identity;
            }
            if (m_animationData == animation && animation.Factor >= 1f) {
                FinishAnimation();
            }
        }

        private static void SwapScreens(AnimationData animation) {
            if (animation.OldScreen != null) {
                animation.OldScreen.Leave();
                ModsManager.HookAction(
                    "OnScreenLeaved",
                    loader => {
                        loader.OnScreenLeaved(animation.OldScreen);
                        return false;
                    }
                );
                CommunityToastManager.DetachFromScreen(animation.OldScreen);
                RootWidget.Children.Remove(animation.OldScreen);
                DialogsManager.DismissDialogsOwnedBy(animation.OldScreen);
            }
            if (animation.NewScreen != null) {
                RootWidget.Children.Insert(0, animation.NewScreen);
                animation.NewScreen.ColorTransform = Color.Transparent;
                animation.NewScreen.Enter(animation.Parameters);
                ModsManager.HookAction(
                    "OnScreenEntered",
                    loader => {
                        loader.OnScreenEntered(animation.NewScreen, animation.Parameters);
                        return false;
                    }
                );
            }
            if (m_animationData == animation) {
                RootWidget.IsUpdateEnabled = true;
            }
        }

        public static void EndAnimation() => RunNavigation(FinishAnimation);

        static void FinishAnimation() {
            AnimationData animation = m_animationData;
            if (animation == null) {
                return;
            }
            // 下一个导航请求可能在新屏幕入树前结束渐隐。
            if (animation.Factor < 0.5f) {
                animation.Factor = 0.5f;
                SwapScreens(animation);
            }
            if (m_animationData == animation) {
                if (animation.NewScreen != null) {
                    animation.NewScreen.ColorTransform = Color.White;
                    animation.NewScreen.RenderTransform = Matrix.Identity;
                }
                m_animationData = null;
            }
        }

        public static string GetScreenName(Screen screen) {
            string key = m_screens.FirstOrDefault(kvp => kvp.Value == screen).Key;
            if (key == null) {
                return string.Empty;
            }
            return key;
        }

        public static void AnimateVrQuad() {
            if (Time.FrameIndex >= 5) {
                float num = 6f;
                Matrix hmdMatrix = VrManager.HmdMatrix;
                Vector3 hmdForward = hmdMatrix.Forward * new Vector3(1f, 0f, 1f);
                if (hmdForward.LengthSquared() < 0.001f) return;
                Vector3 vector = hmdMatrix.Translation
                    + num * (Vector3.Normalize(hmdForward) + new Vector3(0f, 0.1f, 0f));
                if (!m_vrQuadInitialized) {
                    m_vrQuadPosition = vector;
                    m_vrQuadInitialized = true;
                }
                if (Vector3.Distance(m_vrQuadPosition, vector) > 0f) {
                    Vector3 v = vector * new Vector3(1f, 0f, 1f) - m_vrQuadPosition * new Vector3(1f, 0f, 1f);
                    Vector3 v2 = vector * new Vector3(0f, 1f, 0f) - m_vrQuadPosition * new Vector3(0f, 1f, 0f);
                    float num2 = v.Length();
                    float num3 = v2.Length();
                    m_vrQuadPosition += v * MathUtils.Min(0.75f * MathF.Pow(MathUtils.Max(num2 - 0.15f * num, 0f), 0.33f) * Time.FrameDuration, 1f);
                    m_vrQuadPosition += v2 * MathUtils.Min(1.5f * MathF.Pow(MathUtils.Max(num3 - 0.05f * num, 0f), 0.33f) * Time.FrameDuration, 1f);
                }
                Vector2 vector2 = new(m_uiRenderTarget.Width / (float)m_uiRenderTarget.Height, 1f);
                vector2 /= MathUtils.Max(vector2.X, vector2.Y);
                vector2 *= 7.5f;
                m_vrQuadMatrix.Forward = Vector3.Normalize(hmdMatrix.Translation - m_vrQuadPosition);
                m_vrQuadMatrix.Right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, m_vrQuadMatrix.Forward)) * vector2.X;
                m_vrQuadMatrix.Up = Vector3.Normalize(Vector3.Cross(m_vrQuadMatrix.Forward, m_vrQuadMatrix.Right)) * vector2.Y;
                m_vrQuadMatrix.Translation = m_vrQuadPosition - 0.5f * (m_vrQuadMatrix.Right + m_vrQuadMatrix.Up);
                RootWidget.WidgetsHierarchyInput.VrQuadMatrix = m_vrQuadMatrix;
            }
        }

        public static void DrawVrQuad() {
            QueueQuad(
                m_pr3.TexturedBatch(
                    m_uiRenderTarget,
                    false,
                    0,
                    DepthStencilState.Default,
                    RasterizerState.CullNoneScissor,
                    BlendState.Opaque,
                    SamplerState.LinearClamp
                ),
                m_vrQuadMatrix.Translation,
                m_vrQuadMatrix.Right,
                m_vrQuadMatrix.Up,
                Color.White
            );
        }

        public static void DrawVrBackground() {
            Matrix hmdMatrix = VrManager.HmdMatrix;
            TexturedBatch3D batch = m_pr3.TexturedBatch(ContentManager.Get<Texture2D>("Textures/Star"));
            Random.Seed(0);
            for (int i = 0; i < 1500; i++) {
                float f = MathF.Pow(Random.Float(0f, 1f), 6f);
                Color rGB = (MathUtils.Lerp(0.05f, 0.4f, f) * Color.White).RGB;
                int num = 6;
                Vector3 vector = Random.Vector3(500f);
                Vector3 vector2 = Vector3.Normalize(Vector3.Cross(vector, Vector3.UnitY)) * num;
                Vector3 up = Vector3.Normalize(Vector3.Cross(vector2, vector)) * num;
                QueueQuad(batch, vector + hmdMatrix.Translation, vector2, up, rGB);
            }
            if (BlockTextureAtlas.SlotCount == 0) {
                return;
            }
            TexturedBatch3D batch2 = m_pr3.TexturedBatch(
                ContentManager.Get<Texture2D>(BlocksTexturesManager.DefaultAtlasAsset),
                true,
                1,
                null,
                null,
                null,
                SamplerState.PointClamp
            );
            Vector4 floorTexture = BlockTextureAtlas.GetBounds(67);
            for (int j = -8; j <= 8; j++) {
                for (int k = -8; k <= 8; k++) {
                    float num2 = 1f;
                    float num3 = 1f;
                    Vector3 vector3 = new Vector3((j - 0.5f) * num2, 0f, (k - 0.5f) * num2)
                        + new Vector3(MathF.Round(hmdMatrix.Translation.X), 0f, MathF.Round(hmdMatrix.Translation.Z));
                    float num4 = Vector3.Distance(vector3, hmdMatrix.Translation);
                    float num5 = MathUtils.Lerp(1f, 0f, MathUtils.Saturate(num4 / 7f));
                    if (num5 > 0f) {
                        QueueQuad(
                            batch2,
                            vector3,
                            new Vector3(num3, 0f, 0f),
                            new Vector3(0f, 0f, num3),
                            Color.Gray * num5,
                            new Vector2(floorTexture.X, floorTexture.Y),
                            new Vector2(floorTexture.Z, floorTexture.W)
                        );
                    }
                }
            }
        }

        public static void LayoutAndDrawWidgets() {
            if (m_animationData != null) {
                Display.Clear(Color.Black, 1f, 0);
            }
            float num = 850f / Math.Clamp(SettingsManager.UIScale, 0.5f, 1.2f) * DebugUiScale;
            Vector2 vector = new(Display.Viewport.Width, Display.Viewport.Height);
            float num2 = vector.X / num;
            Vector2 availableSize = new(num, num / vector.X * vector.Y);
            float num3 = num * 9f / 16f;
            if (vector.Y / num2 < num3) {
                num2 = vector.Y / num3;
                availableSize = new Vector2(num3 / vector.Y * vector.X, num3);
            }
            FinalUiScale = 1f / num2;
            RootWidget.LayoutTransform = Matrix.CreateScale(num2, num2, 1f);
            if (SettingsManager.UpsideDownLayout) {
                RootWidget.LayoutTransform *= new Matrix(
                    -1f,
                    0f,
                    0f,
                    0f,
                    0f,
                    -1f,
                    0f,
                    0f,
                    0f,
                    0f,
                    1f,
                    0f,
                    0f,
                    0f,
                    0f,
                    1f
                );
            }
            Widget.LayoutWidgetsHierarchy(RootWidget, availableSize);
            Widget.DrawWidgetsHierarchy(RootWidget);
        }

        public static void QueueQuad(FlatBatch3D batch, Vector3 corner, Vector3 right, Vector3 up, Color color) {
            Vector3 p = corner + right;
            Vector3 p2 = corner + right + up;
            Vector3 p3 = corner + up;
            batch.QueueQuad(corner, p, p2, p3, color);
        }

        public static void QueueQuad(TexturedBatch3D batch, Vector3 center, Vector3 right, Vector3 up, Color color) {
            QueueQuad(
                batch,
                center,
                right,
                up,
                color,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f)
            );
        }

        public static void QueueQuad(TexturedBatch3D batch,
            Vector3 corner,
            Vector3 right,
            Vector3 up,
            Color color,
            Vector2 tc1,
            Vector2 tc2) {
            Vector3 p = corner + right;
            Vector3 p2 = corner + right + up;
            Vector3 p3 = corner + up;
            batch.QueueQuad(
                corner,
                p,
                p2,
                p3,
                new Vector2(tc1.X, tc2.Y),
                new Vector2(tc2.X, tc2.Y),
                new Vector2(tc2.X, tc1.Y),
                new Vector2(tc1.X, tc1.Y),
                color
            );
        }

        public static void UpdateTopBarMarginLeft() {
            if (SettingsManager.AdaptEdgeToEdgeDisplay
                && CurrentScreen?.Children.Find<BevelledButtonWidget>("TopBar.Back", false)?.ParentWidget?.ParentWidget is CanvasWidget topBar
                && topBar.Size.X == 64f) {
                topBar.MarginLeft = Window.DisplayCutoutInsets.X * FinalUiScale;
            }
        }

        public static void ResetAllTopBarMarginLeft() {
            foreach (Screen screen in m_screens.Values) {
                if (screen.Children.Find<BevelledButtonWidget>("TopBar.Back", false)?.ParentWidget?.ParentWidget is CanvasWidget topBar
                    && topBar.Size.X == 64f) {
                    topBar.MarginLeft = 0f;
                }
            }
        }
    }
}
