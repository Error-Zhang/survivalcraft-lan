using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Engine;
using Engine.Graphics;
using Game;
using Silk.NET.OpenGLES;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ViewWidgetRenderStateTest {
    [Fact]
    public void FailedScalingSetupRestoresCallerRenderState() {
        using DisplayFixture display = new();
        display.SetCustomState();
        TestView view = CreateView();
        InvalidOperationException failure = new("Test scaling setup failure.");
        view.Setup = () => {
            Display.RenderTarget = CreateRenderTarget();
            throw failure;
        };

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => view.DrawToScreen(null)));
        display.AssertCustomState();
        Assert.False(view.Composited);
    }

    [Theory]
    [InlineData("OpenGL ES 3.2", "GL_EXT_sRGB GL_EXT_sRGB_write_control GL_OES_depth24", true)]
    [InlineData("OpenGL ES 3.2", "GL_EXT_sRGB_write_control_extra", false)]
    [InlineData("OpenGL ES 3.2", null, false)]
    [InlineData("4.6.0 Vendor", null, true)]
    [InlineData("2.1 Vendor", null, false)]
    public void SrgbWriteControlRequiresAnExactEsExtensionOrDesktopCore(string version, string extensions, bool supported) {
        var detect = typeof(GLWrapper).GetMethod("HasFramebufferSrgbWriteControl", BindingFlags.Static | BindingFlags.NonPublic)!
            .CreateDelegate<Func<string, string, bool>>();

        Assert.Equal(supported, detect(version, extensions));
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, true)]
    public void EyeRenderingUsesTheDriverSrgbCapabilityAndRestoresItsOriginalState(bool supported, bool initiallyEnabled, bool drawingFails) {
        using DisplayFixture display = new();
        display.SetCustomState();
        using EyeGraphicsFixture graphics = new(false, supported, initiallyEnabled);
        FieldInfo backendField = typeof(VrManager).GetField("_backend", BindingFlags.NonPublic | BindingFlags.Static)!;
        IVrBackend previousBackend = (IVrBackend)backendField.GetValue(null);
        IVrBackend backend = DispatchProxy.Create<IVrBackend, TestEyeBackend>();
        VrManager.SetBackend(backend);
        InvalidOperationException drawFailure = new("模拟眼睛绘制失败");
        int draws = 0;
        try {
            Assert.True(VrManager.BeginFrame());
            if (drawingFails) {
                Assert.Same(drawFailure, Assert.Throws<InvalidOperationException>(() => VrManager.RenderToEyes(DrawEye)));
            }
            else {
                VrManager.RenderToEyes(DrawEye);
            }
        }
        finally {
            VrManager.EndFrame();
            VrManager.SetBackend(previousBackend);
        }

        Assert.Equal(drawingFails ? 1 : 2, draws);
        Assert.Equal(initiallyEnabled, graphics.SrgbEnabled);
        Assert.Equal(supported ? 1 : 0, graphics.SrgbQueries);
        Assert.Equal(supported ? 2 * draws + 1 : 0, graphics.SrgbChanges);
        if (supported) {
            Assert.True(GLWrapper.TryGetCachedEnabled(EnableCap.FramebufferSrgb, out bool cachedSrgb));
            Assert.Equal(initiallyEnabled, cachedSrgb);
        }
        display.AssertCustomState();
        graphics.AssertFramebufferRestored();

        void DrawEye(Game.VrEye eye, EyeFrame frame) {
            draws++;
            Assert.Equal(!supported && initiallyEnabled, graphics.SrgbEnabled);
            if (supported) {
                // 模拟渲染回调直接调用 GL，绕过引擎缓存。
                GLWrapper.GL.Enable(EnableCap.FramebufferSrgb);
            }
            if (drawingFails) {
                throw drawFailure;
            }
        }
    }

    [Fact]
    public void ScalingCompositeUsesCallerViewportAndScissor() {
        using DisplayFixture display = new();
        display.SetCustomState();
        TestView view = CreateView();
        view.Setup = () => Display.RenderTarget = CreateRenderTarget();
        view.Composite = display.AssertCustomState;

        view.DrawToScreen(null);

        Assert.True(view.Composited);
        display.AssertCustomState();
    }

    [Fact]
    public void FailedVrEyeAcquisitionPreservesCallerViewportAndScissor() {
        using DisplayFixture display = new();
        display.SetCustomState();
        TestView view = CreateView();
        view.WidgetsHierarchyInput = new WidgetInput(WidgetInputDevice.VrControllers);
        FieldInfo backendField = typeof(VrManager).GetField("_backend", BindingFlags.NonPublic | BindingFlags.Static)!;
        IVrBackend previousBackend = (IVrBackend)backendField.GetValue(null);
        IVrBackend failingBackend = DispatchProxy.Create<IVrBackend, TestEyeBackend>();
        TestEyeBackend fake = (TestEyeBackend)(object)failingBackend;
        fake.UnavailableEye = Engine.VrEye.Left;
        int cachedFramebuffer = GLWrapper.m_framebuffer;
        // 眼睛纹理获取失败发生在绘制之前，保留已有帧缓冲绑定。
        GLWrapper.m_framebuffer = GLWrapper.m_mainFramebuffer;
        VrManager.SetBackend(failingBackend);
        try {
            Assert.True(VrManager.BeginFrame());
            view.DrawToScreen(null);
            display.AssertCustomState();
            Assert.False(view.Composited);
            VrManager.EndFrame();
            Assert.Equal(["get Left", "end empty"], fake.Calls);
        }
        finally {
            VrManager.EndFrame();
            VrManager.SetBackend(previousBackend);
            GLWrapper.m_framebuffer = cachedFramebuffer;
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void IncompleteStereoFrameIsEmptyAndNextFrameCanSubmit(bool failRelease, bool unknownFramebuffer) {
        using DisplayFixture display = new();
        display.SetCustomState();
        using EyeGraphicsFixture graphics = new(unknownFramebuffer);
        FieldInfo backendField = typeof(VrManager).GetField("_backend", BindingFlags.NonPublic | BindingFlags.Static)!;
        IVrBackend previousBackend = (IVrBackend)backendField.GetValue(null);
        IVrBackend backend = DispatchProxy.Create<IVrBackend, TestEyeBackend>();
        TestEyeBackend fake = (TestEyeBackend)(object)backend;
        if (failRelease) {
            fake.UnreleasedEye = Engine.VrEye.Left;
        }
        else {
            fake.UnavailableEye = Engine.VrEye.Right;
        }

        VrManager.SetBackend(backend);
        List<Game.VrEye> drawn = [];
        try {
            Assert.True(VrManager.BeginFrame());
            VrManager.RenderToEyes((eye, _) => drawn.Add(eye));
            VrManager.EndFrame();
            display.AssertCustomState();
            graphics.AssertFramebufferRestored();
            Assert.Equal(
                failRelease
                    ? ["get Left", "get Right", "release Left", "release Right", "end empty"]
                    : new[] { "get Left", "get Right", "release Left", "end empty" },
                fake.Calls
            );
            Assert.Equal(failRelease ? [Game.VrEye.Left, Game.VrEye.Right] : new[] { Game.VrEye.Left }, drawn);
            fake.Calls.Clear();
            drawn.Clear();
            fake.UnavailableEye = null;
            fake.UnreleasedEye = null;

            Assert.True(VrManager.BeginFrame());
            VrManager.RenderToEyes((eye, _) => drawn.Add(eye));
            VrManager.EndFrame();
            VrManager.EndFrame();

            display.AssertCustomState();
            graphics.AssertFramebufferRestored();
            Assert.Equal(["get Left", "get Right", "release Left", "release Right", "end stereo"], fake.Calls);
            Assert.Equal([Game.VrEye.Left, Game.VrEye.Right], drawn);
        }
        finally {
            VrManager.EndFrame();
            VrManager.SetBackend(previousBackend);
        }
    }

    static TestView CreateView() {
        GameWidget gameWidget = (GameWidget)RuntimeHelpers.GetUninitializedObject(typeof(GameWidget));
        gameWidget.GuiWidget = new CanvasWidget();
        gameWidget.m_activeCamera = new FixedCamera(gameWidget);
        return new TestView { GameWidget = gameWidget, m_subsystemDrawing = new SubsystemDrawing() };
    }

    static RenderTarget2D CreateRenderTarget() {
        RenderTarget2D target = (RenderTarget2D)RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        target.Width = 64;
        target.Height = 48;
        return target;
    }

    sealed class DisplayFixture : IDisposable {
        readonly RenderTarget2D m_previousTarget = Display.RenderTarget;
        readonly Viewport m_previousViewport = Display.Viewport;
        readonly Rectangle m_previousScissor = Display.ScissorRectangle;
        readonly RenderTarget2D m_target = CreateRenderTarget();
        readonly Viewport m_viewport = new(2, 3, 31, 29);
        readonly Rectangle m_scissor = new(7, 11, 15, 17);

        public void SetCustomState() {
            Display.RenderTarget = m_target;
            Display.Viewport = m_viewport;
            Display.ScissorRectangle = m_scissor;
        }

        public void AssertCustomState() {
            Assert.Same(m_target, Display.RenderTarget);
            Assert.Equal(m_viewport, Display.Viewport);
            Assert.Equal(m_scissor, Display.ScissorRectangle);
        }

        public void Dispose() {
            Display.RenderTarget = m_previousTarget;
            Display.Viewport = m_previousViewport;
            Display.ScissorRectangle = m_previousScissor;
        }
    }

    sealed class TestView : ViewWidget {
        public Action Setup;
        public Action Composite;
        public bool Composited;

        public override void SetupScalingRenderTarget() => Setup();

        public override void ApplyScalingRenderTarget(DrawContext dc) {
            Composited = true;
            Composite?.Invoke();
        }
    }

    public class TestEyeBackend : DispatchProxy {
        public Engine.VrEye? UnavailableEye;
        public Engine.VrEye? UnreleasedEye;
        public readonly List<string> Calls = [];

        protected override object Invoke(MethodInfo targetMethod, object[] args) {
            switch (targetMethod.Name) {
                case nameof(IVrBackend.BeginFrame):
                    return true;
                case nameof(IVrBackend.TryGetEyeFrame):
                    Engine.VrEye requestedEye = (Engine.VrEye)args[0];
                    Calls.Add($"get {requestedEye}");
                    args[1] = new EyeFrame { Fbo = GLWrapper.m_mainFramebuffer };
                    return requestedEye != UnavailableEye;
                case nameof(IVrBackend.ReleaseEye):
                    Engine.VrEye releasedEye = (Engine.VrEye)args[0];
                    Calls.Add($"release {releasedEye}");
                    return releasedEye != UnreleasedEye;
                case nameof(IVrBackend.EndFrame):
                    Calls.Add("end stereo");
                    return null;
                case nameof(IVrBackend.EndFrameEmpty):
                    Calls.Add("end empty");
                    return null;
                case "get_ControllerType":
                    return VrControllerType.Unknown;
                case "get_HasCompanionWindow":
                    return false;
                case "get_SwapchainWidth":
                case "get_SwapchainHeight":
                    return 64;
                default:
                    throw new NotSupportedException(targetMethod.Name);
            }
        }
    }

    sealed unsafe class EyeGraphicsFixture : IDisposable {
        const int MainFramebuffer = 11;
        const int CustomFramebuffer = 27;
        const int RenderTargetFramebuffer = 31;
        static int s_boundFramebuffer;
        static bool s_srgbEnabled;
        static int s_srgbQueries;
        static int s_srgbChanges;
        public bool SrgbEnabled => s_srgbEnabled;
        public int SrgbQueries => s_srgbQueries;
        public int SrgbChanges => s_srgbChanges;
        readonly int m_expectedFramebuffer;
        readonly GL m_previousApi = GLWrapper.GL;
        readonly bool m_previousSupportsSrgb = GLWrapper.SupportsFramebufferSrgbWriteControl;
        readonly int m_previousMainFramebuffer = GLWrapper.m_mainFramebuffer;
        readonly int m_previousFramebuffer = GLWrapper.m_framebuffer;
        readonly Viewport? m_previousViewport = GLWrapper.m_viewport;
        readonly Rectangle? m_previousScissor = GLWrapper.m_scissorRectangle;
        readonly Vector4? m_previousClearColor = GLWrapper.m_clearColor;
        readonly float? m_previousClearDepth = GLWrapper.m_clearDepth;
        readonly int? m_previousColorMask = GLWrapper.m_colorMask;
        readonly bool? m_previousDepthMask = GLWrapper.m_depthMask;
        readonly Dictionary<EnableCap, bool> m_previousStates = GLWrapper.CaptureCachedEnabledStates();
        readonly GL m_api = GL.GetApi(name => name switch {
            "glBindFramebuffer" => (nint)(delegate* unmanaged<uint, uint, void>)&RecordFramebuffer,
            "glBindRenderbuffer" => (nint)(delegate* unmanaged<uint, uint, void>)&IgnoreRenderbuffer,
            "glClear" => (nint)(delegate* unmanaged<uint, void>)&IgnoreClear,
            "glViewport" or "glScissor" => (nint)(delegate* unmanaged<int, int, uint, uint, void>)&IgnoreRectangle,
            "glDepthRangef" => (nint)(delegate* unmanaged<float, float, void>)&IgnoreDepthRange,
            "glIsEnabled" => (nint)(delegate* unmanaged<uint, byte>)&QuerySrgbState,
            "glEnable" => (nint)(delegate* unmanaged<uint, void>)&EnableSrgb,
            "glDisable" => (nint)(delegate* unmanaged<uint, void>)&DisableSrgb,
            _ => throw new NotSupportedException(name)
        });

        public EyeGraphicsFixture(bool unknownFramebuffer, bool supportsSrgb = false, bool srgbEnabled = false) {
            SetApi(m_api);
            SetSupportsSrgb(supportsSrgb);
            s_srgbEnabled = srgbEnabled;
            s_srgbQueries = 0;
            s_srgbChanges = 0;
            Display.RenderTarget.m_frameBuffer = RenderTargetFramebuffer;
            m_expectedFramebuffer = unknownFramebuffer ? RenderTargetFramebuffer : CustomFramebuffer;
            s_boundFramebuffer = m_expectedFramebuffer;
            GLWrapper.m_mainFramebuffer = MainFramebuffer;
            GLWrapper.m_framebuffer = unknownFramebuffer ? -1 : CustomFramebuffer;
            GLWrapper.m_viewport = new Viewport(0, 0, 64, 64);
            GLWrapper.m_scissorRectangle = new Rectangle(0, 0, 64, 64);
            GLWrapper.m_clearColor = new Vector4(0, 0, 0, 1);
            GLWrapper.m_clearDepth = 1f;
            GLWrapper.m_colorMask = 0xF;
            GLWrapper.m_depthMask = true;
            GLWrapper.RestoreCachedEnabledStates(new Dictionary<EnableCap, bool> {
                [EnableCap.FramebufferSrgb] = !srgbEnabled,
                [EnableCap.ScissorTest] = false
            });
        }

        public void AssertFramebufferRestored() {
            Assert.Equal(MainFramebuffer, GLWrapper.m_mainFramebuffer);
            Assert.Equal(m_expectedFramebuffer, GLWrapper.m_framebuffer);
            Assert.Equal(m_expectedFramebuffer, s_boundFramebuffer);
        }

        public void Dispose() {
            GLWrapper.m_mainFramebuffer = m_previousMainFramebuffer;
            GLWrapper.m_framebuffer = m_previousFramebuffer;
            GLWrapper.m_viewport = m_previousViewport;
            GLWrapper.m_scissorRectangle = m_previousScissor;
            GLWrapper.m_clearColor = m_previousClearColor;
            GLWrapper.m_clearDepth = m_previousClearDepth;
            GLWrapper.m_colorMask = m_previousColorMask;
            GLWrapper.m_depthMask = m_previousDepthMask;
            GLWrapper.RestoreCachedEnabledStates(m_previousStates);
            SetApi(m_previousApi);
            SetSupportsSrgb(m_previousSupportsSrgb);
            m_api.Dispose();
        }

        static void SetApi(GL api) => typeof(GLWrapper).GetProperty(nameof(GLWrapper.GL))!.SetValue(null, api);

        static void SetSupportsSrgb(bool supported) =>
            typeof(GLWrapper).GetProperty(nameof(GLWrapper.SupportsFramebufferSrgbWriteControl))!.SetValue(null, supported);

        [UnmanagedCallersOnly]
        static byte QuerySrgbState(uint capability) {
            s_srgbQueries++;
            return (byte)(s_srgbEnabled ? 1 : 0);
        }

        [UnmanagedCallersOnly]
        static void EnableSrgb(uint capability) {
            s_srgbChanges++;
            s_srgbEnabled = true;
        }

        [UnmanagedCallersOnly]
        static void DisableSrgb(uint capability) {
            s_srgbChanges++;
            s_srgbEnabled = false;
        }

        [UnmanagedCallersOnly]
        static void RecordFramebuffer(uint target, uint framebuffer) => s_boundFramebuffer = (int)framebuffer;

        [UnmanagedCallersOnly]
        static void IgnoreRenderbuffer(uint target, uint buffer) { }

        [UnmanagedCallersOnly]
        static void IgnoreClear(uint mask) { }

        [UnmanagedCallersOnly]
        static void IgnoreRectangle(int x, int y, uint width, uint height) { }

        [UnmanagedCallersOnly]
        static void IgnoreDepthRange(float near, float far) { }
    }
}
