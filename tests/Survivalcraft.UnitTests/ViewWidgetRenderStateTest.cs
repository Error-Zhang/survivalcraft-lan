using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Game;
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
        InvalidOperationException failure = new("Test eye acquisition failure.");
        FieldInfo backendField = typeof(VrManager).GetField("_backend", BindingFlags.NonPublic | BindingFlags.Static)!;
        IVrBackend previousBackend = (IVrBackend)backendField.GetValue(null);
        IVrBackend failingBackend = DispatchProxy.Create<IVrBackend, FailingEyeBackend>();
        ((FailingEyeBackend)(object)failingBackend).Failure = failure;
        int cachedFramebuffer = GLWrapper.m_framebuffer;
        // 眼睛纹理获取失败发生在绘制之前，保留已有帧缓冲绑定。
        GLWrapper.m_framebuffer = GLWrapper.m_mainFramebuffer;
        VrManager.SetBackend(failingBackend);
        try {
            Assert.True(VrManager.BeginFrame());
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => view.DrawToScreen(null)));
            display.AssertCustomState();
            Assert.False(view.Composited);
        }
        finally {
            VrManager.EndFrame();
            VrManager.SetBackend(previousBackend);
            GLWrapper.m_framebuffer = cachedFramebuffer;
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

    public class FailingEyeBackend : DispatchProxy {
        public InvalidOperationException Failure;

        protected override object Invoke(MethodInfo targetMethod, object[] args) => targetMethod.Name switch {
            nameof(IVrBackend.BeginFrame) => true,
            nameof(IVrBackend.GetEyeFrame) => throw Failure,
            nameof(IVrBackend.ReleaseEye) or nameof(IVrBackend.EndFrame) => null,
            "get_ControllerType" => VrControllerType.Unknown,
            "get_HasCompanionWindow" => false,
            "get_SwapchainWidth" or "get_SwapchainHeight" => 64,
            _ => throw new NotSupportedException(targetMethod.Name)
        };
    }
}