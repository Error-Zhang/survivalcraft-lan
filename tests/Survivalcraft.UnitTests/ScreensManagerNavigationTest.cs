using Engine.Input;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ScreensManagerNavigationTest {
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterruptedFadeSerializesNavigationFromALifecycleCallback(bool redirectOnEnter) {
        using NavigationFixture fixture = new();
        List<string> callbacks = [];
        TestScreen first = new();
        TestScreen entering = new();
        TestScreen requested = new();
        TestScreen redirect = new();
        object marker = new();
        first.OnLeave = () => {
            callbacks.Add("first leave");
            if (!redirectOnEnter) {
                ScreensManager.SwitchScreen(redirect, marker);
            }
        };
        entering.OnEnter = _ => callbacks.Add("entering enter");
        entering.OnLeave = () => callbacks.Add("entering leave");
        requested.OnEnter = _ => callbacks.Add("requested enter");
        requested.OnLeave = () => callbacks.Add("requested leave");
        redirect.OnEnter = _ => callbacks.Add("redirect enter");
        using ScreenEnteredHook hook = new(screen => {
            if (redirectOnEnter && ReferenceEquals(screen, entering)) {
                ScreensManager.SwitchScreen(redirect, marker);
            }
        });

        ScreensManager.SwitchScreen(first);
        ScreensManager.EndAnimation();
        ScreensManager.SwitchScreen(entering);
        ScreensManager.SwitchScreen(requested);
        ScreensManager.EndAnimation();

        Assert.Same(redirect, ScreensManager.CurrentScreen);
        Assert.Same(requested, ScreensManager.PreviousScreen);
        Assert.Equal<Screen>([requested, entering, first], ScreensManager.HistoryStack);
        Assert.Same(redirect, Assert.Single(ScreensManager.RootWidget.Children));
        Assert.Same(marker, Assert.Single(redirect.EnterParameters));
        Assert.Equal<string>(["first leave", "entering enter", "entering leave", "requested enter", "requested leave", "redirect enter"], callbacks);
        Assert.True(ScreensManager.RootWidget.IsUpdateEnabled);
        Assert.False(ScreensManager.IsAnimating);
    }

    [Fact]
    public void ScreenTableRebuildAppliesQueuedNavigationAfterRemappingHistory() {
        using NavigationFixture fixture = new();
        TestScreen oldFirst = new();
        TestScreen oldTarget = new();
        ScreensManager.AddScreen("First", oldFirst);
        ScreensManager.AddScreen("Target", oldTarget);
        ScreensManager.SwitchScreen("First");
        ScreensManager.EndAnimation();
        using ScreenEnteredHook hook = new(screen => {
            if (ReferenceEquals(screen, ScreensManager.FindScreen<TestScreen>("First"))) {
                ScreensManager.SwitchScreen("Target");
            }
        });

        ScreensManager.RebuildAllScreens();
        ScreensManager.EndAnimation();

        TestScreen rebuiltFirst = ScreensManager.FindScreen<TestScreen>("First");
        TestScreen rebuiltTarget = ScreensManager.FindScreen<TestScreen>("Target");
        Assert.NotSame(oldFirst, rebuiltFirst);
        Assert.NotSame(oldTarget, rebuiltTarget);
        Assert.Same(rebuiltTarget, ScreensManager.CurrentScreen);
        Assert.Same(rebuiltTarget, Assert.Single(ScreensManager.RootWidget.Children));
        Assert.Same(rebuiltFirst, ScreensManager.PreviousScreen);
        Assert.Same(rebuiltFirst, Assert.Single(ScreensManager.HistoryStack));
        Assert.True(oldFirst.Disposed);
        Assert.True(oldTarget.Disposed);
    }

    sealed class NavigationFixture : IDisposable {
        readonly ContainerWidget m_root = ScreensManager.RootWidget;
        readonly Screen m_current = ScreensManager.CurrentScreen;
        readonly Screen m_previous = ScreensManager.PreviousScreen;
        readonly Screen[] m_history = ScreensManager.HistoryStack.ToArray();
        readonly ScreensManager.AnimationData m_animation = ScreensManager.m_animationData;
        readonly Dictionary<string, Screen> m_screens = ScreensManager.m_screens;
        readonly bool m_mouseVisible = Mouse.IsMouseVisible;

        public NavigationFixture() {
            ScreensManager.RootWidget = new CanvasWidget { WidgetsHierarchyInput = new WidgetInput(WidgetInputDevice.None) };
            ScreensManager.CurrentScreen = null;
            ScreensManager.PreviousScreen = null;
            ScreensManager.HistoryStack.Clear();
            ScreensManager.m_animationData = null;
            ScreensManager.m_screens = [];
        }

        public void Dispose() {
            ScreensManager.RootWidget = m_root;
            ScreensManager.CurrentScreen = m_current;
            ScreensManager.PreviousScreen = m_previous;
            ScreensManager.HistoryStack.Clear();
            for (int index = m_history.Length - 1; index >= 0; index--) {
                ScreensManager.HistoryStack.Push(m_history[index]);
            }
            ScreensManager.m_animationData = m_animation;
            ScreensManager.m_screens = m_screens;
            Mouse.IsMouseVisible = m_mouseVisible;
        }
    }

    sealed class ScreenEnteredHook : IDisposable {
        const string HookName = "OnScreenEntered";
        readonly ModsManager.ModHook m_previous;

        public ScreenEnteredHook(Action<Screen> onEnter) {
            ModsManager.ModHooks.TryGetValue(HookName, out m_previous);
            ModsManager.ModHooks[HookName] = new ModsManager.ModHook(HookName) { Loaders = [new NavigationModLoader(onEnter)] };
        }

        public void Dispose() {
            if (m_previous == null) {
                ModsManager.ModHooks.Remove(HookName);
            }
            else {
                ModsManager.ModHooks[HookName] = m_previous;
            }
        }
    }

    sealed class NavigationModLoader(Action<Screen> onEnter) : ModLoader {
        public override void OnScreenEntered(Screen screen, object[] screenParameters) => onEnter(screen);
    }

    public sealed class TestScreen : Screen {
        public Action<object[]> OnEnter;
        public Action OnLeave;
        public object[] EnterParameters;
        public bool Disposed;

        public override void Enter(object[] parameters) {
            EnterParameters = parameters;
            OnEnter?.Invoke(parameters);
        }

        public override void Leave() => OnLeave?.Invoke();

        public override void Dispose() {
            Disposed = true;
            base.Dispose();
        }
    }
}