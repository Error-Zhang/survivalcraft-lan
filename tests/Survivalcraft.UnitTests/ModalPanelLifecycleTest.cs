using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class ModalPanelLifecycleTest {
    [Fact]
    public void ClosingClearsActivePanelImmediatelyAndAllowsReopeningTheSameWidget() {
        CanvasWidget container = new();
        ComponentGui gui = new() { m_modalPanelContainerWidget = container };
        CanvasWidget panel = new();
        gui.ModalPanelWidget = panel;
        gui.EndModalPanelAnimation();

        gui.ModalPanelWidget = null;

        Assert.Null(gui.ModalPanelWidget);
        Assert.Same(panel, Assert.Single(container.Children));
        Assert.False(panel.IsUpdateEnabled);
        Assert.False(panel.IsHitTestSubtreeEnabled);

        gui.ModalPanelWidget = panel;

        Assert.True(panel.IsUpdateEnabled);
        Assert.True(panel.IsHitTestSubtreeEnabled);
        gui.EndModalPanelAnimation();

        Assert.Same(panel, gui.ModalPanelWidget);
        Assert.Same(panel, Assert.Single(container.Children));
        Assert.Same(container, panel.ParentWidget);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LifecycleCleanupDetachesBothPanelsDuringReplacement(bool dispose) {
        CanvasWidget container = new();
        ComponentGui gui = new() { m_modalPanelContainerWidget = container };
        CanvasWidget outgoing = new();
        CanvasWidget incoming = new();
        gui.ModalPanelWidget = outgoing;
        gui.EndModalPanelAnimation();
        gui.ModalPanelWidget = incoming;
        Assert.Same(container, outgoing.ParentWidget);
        Assert.Same(container, incoming.ParentWidget);

        if (dispose) {
            gui.Dispose();
        }
        else {
            gui.OnEntityRemoved();
        }

        Assert.Null(gui.ModalPanelWidget);
        Assert.Empty(container.Children);
        Assert.Null(outgoing.ParentWidget);
        Assert.Null(incoming.ParentWidget);
    }

    [Fact]
    public void ModalPanelHookReceivesLogicalPreviousAndNextWidgetReferences() {
        const string hookName = nameof(ModLoader.OnModalPanelWidgetSet);
        ModsManager.TryGetHook(hookName, out ModsManager.ModHook previousHook);
        RecordingModalPanelHook observer = new();
        ModsManager.ModHook hook = new(hookName);
        hook.Add(observer);
        ComponentGui gui = new() { m_modalPanelContainerWidget = new CanvasWidget() };
        CanvasWidget first = new();
        CanvasWidget second = new();
        try {
            ModsManager.SetHookForTesting(hookName, hook);
            gui.ModalPanelWidget = first;
            gui.ModalPanelWidget = first;
            gui.ModalPanelWidget = second;
            gui.ModalPanelWidget = null;
            gui.ModalPanelWidget = second;

            Assert.Collection(observer.Changes,
                change => AssertPanelChange(change, gui, null, first),
                change => AssertPanelChange(change, gui, first, second),
                change => AssertPanelChange(change, gui, second, null),
                change => AssertPanelChange(change, gui, null, second));
        }
        finally {
            if (previousHook == null) {
                ModsManager.RemoveHookForTesting(hookName);
            }
            else {
                ModsManager.SetHookForTesting(hookName, previousHook);
            }
        }
    }

    static void AssertPanelChange((ComponentGui Gui, Widget Previous, Widget Next) observed, ComponentGui gui, Widget previous, Widget next) {
        Assert.Same(gui, observed.Gui);
        Assert.Same(previous, observed.Previous);
        Assert.Same(next, observed.Next);
    }

    sealed class RecordingModalPanelHook : ModLoader {
        public List<(ComponentGui Gui, Widget Previous, Widget Next)> Changes { get; } = [];

        public override void OnModalPanelWidgetSet(ComponentGui componentGui, Widget oldWidget, Widget newWidget) =>
            Changes.Add((componentGui, oldWidget, newWidget));
    }
}
