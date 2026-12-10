using Engine;
using Engine.Media;
using Game;
using GameEntitySystem;
using Xunit;

namespace Survivalcraft.UnitTests;

public sealed class GuiContextButtonsTest {
    [Fact]
    public void LosingAnEditableTargetHidesTheEditButtonImmediately() {
        ComponentGui gui = CreateGui();
        gui.UpdateContextButtons(null, canEdit: true, time: 10d);
        Assert.True(gui.m_editItemButton.IsVisible);
        Assert.False(gui.m_crouchButtonWidget.IsVisible);

        gui.UpdateContextButtons(null, canEdit: false, time: 10d);

        Assert.False(gui.m_editItemButton.IsVisible);
        Assert.True(gui.m_crouchButtonWidget.IsVisible);
        Assert.False(gui.m_mountButtonWidget.IsVisible);
    }

    [Fact]
    public void DismountRefreshesButtonsImmediatelyAndThrottlesFollowingMountSearches() {
        ComponentGui gui = CreateGui();
        ComponentMount mount = new();
        Entity mountEntity = new();
        mountEntity.SetComponentsForTesting([mount]);
        ComponentBody mountBody = new() { m_entity = mountEntity };
        ComponentBody riderBody = new() { ParentBody = mountBody };
        CountingRider rider = new() { ComponentCreature = new ComponentCreature { ComponentBody = riderBody } };

        gui.UpdateContextButtons(rider, canEdit: false, time: 10d);
        Assert.True(gui.m_mountButtonWidget.IsVisible);
        Assert.True(gui.m_mountButtonWidget.IsChecked);
        Assert.False(gui.m_crouchButtonWidget.IsVisible);
        Assert.Equal(0, rider.SearchCount);

        riderBody.ParentBody = null;
        gui.UpdateContextButtons(rider, canEdit: false, time: 10d);
        Assert.False(gui.m_mountButtonWidget.IsChecked);
        Assert.False(gui.m_mountButtonWidget.IsVisible);
        Assert.True(gui.m_crouchButtonWidget.IsVisible);
        Assert.Equal(1, rider.SearchCount);

        rider.NearbyMount = mount;
        gui.UpdateContextButtons(rider, canEdit: false, time: 10.25d);
        gui.UpdateContextButtons(rider, canEdit: false, time: 10.5d);
        Assert.False(gui.m_mountButtonWidget.IsVisible);
        Assert.Equal(1, rider.SearchCount);

        gui.UpdateContextButtons(rider, canEdit: false, time: 10.625d);
        Assert.True(gui.m_mountButtonWidget.IsVisible);
        Assert.False(gui.m_mountButtonWidget.IsChecked);
        Assert.False(gui.m_crouchButtonWidget.IsVisible);
        Assert.Equal(2, rider.SearchCount);
    }

    static ComponentGui CreateGui() => new() {
        m_editItemButton = new TestButton(),
        m_crouchButtonWidget = new TestButton(),
        m_mountButtonWidget = new TestButton()
    };

    sealed class CountingRider : ComponentRider {
        public ComponentMount NearbyMount { get; set; }
        public int SearchCount { get; private set; }

        public override ComponentMount FindNearestMount() {
            SearchCount++;
            return NearbyMount;
        }
    }

    sealed class TestButton : ButtonWidget {
        public override bool IsClicked => false;
        public override bool IsChecked { get; set; }
        public override bool IsAutoCheckingEnabled { get; set; }
        public override string Text { get; set; }
        public override BitmapFont Font { get; set; }
        public override Color Color { get; set; }
    }
}
