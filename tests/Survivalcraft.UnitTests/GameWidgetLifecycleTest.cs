using System.Reflection;
using System.Runtime.CompilerServices;
using Engine;
using Engine.Graphics;
using Game;
using GameEntitySystem;
using TemplatesDatabase;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("World block table")]
public sealed class GameWidgetLifecycleTest {
    [Fact]
    public void RemovingPlayerDetachesViewBeforeNotificationAndDisposesResourcesOnce() {
        using ViewsFixture fixture = new();
        TestPlayer player = new();
        player.m_stateMachine.AddState("FirstUpdate", null, null, null);
        fixture.Players.AddPlayerDataForTesting(player);
        GameWidget view = fixture.AttachView(player);
        player.m_spawnDialog = CreateWithoutContent<SpawnDialog>();
        CountingTarget target = CreateWithoutContent<CountingTarget>();
        view.m_vrGuiRenderTarget = target;
        CountingWidget rootChild = new();
        view.m_vrGuiRoot = new VrGuiRootWidget { OwnerGameWidget = view };
        view.m_vrGuiRoot.Children.Add(rootChild);
        CountingWidget viewChild = new();
        view.Children.Add(viewChild);
        int notifications = 0;
        bool notifiedBeforeRelease = false;
        fixture.Views.GameWidgetRemoved += _ => throw new InvalidOperationException("Test notification failure.");
        fixture.Views.GameWidgetRemoved += removed => {
            notifications++;
            notifiedBeforeRelease = ReferenceEquals(removed, view)
                && removed.ParentWidget == null
                && fixture.Views.GameWidgets.Count == 0
                && fixture.Views.GamesWidget.Children.Count == 0
                && target.DisposeCount == 0
                && ReferenceEquals(player.GameWidget, removed)
                && player.m_spawnDialog == null;
            fixture.Views.RemoveGameWidget(removed);
        };

        fixture.Players.RemovePlayerData(player);
        fixture.Views.RemoveGameWidget(view);
        view.Dispose();

        Assert.Equal(1, notifications);
        Assert.True(notifiedBeforeRelease);
        Assert.Same(fixture.Views.GamesWidget, player.SpawnDialogViewParent);
        Assert.Null(player.GameWidget);
        Assert.Null(view.m_vrGuiRenderTarget);
        Assert.Null(view.m_vrGuiRoot);
        Assert.Equal(1, target.DisposeCount);
        Assert.Equal(1, viewChild.DisposeCount);
        Assert.Equal(1, rootChild.DisposeCount);
    }

    [Fact]
    public void CameraUpdateCanRemoveAnotherViewAndAddReplacementWithoutUpdatingItEarly() {
        using ViewsFixture fixture = new();
        PlayerData player = new();
        GameWidget first = fixture.AttachView(new PlayerData());
        GameWidget second = fixture.AttachView(player);
        List<GameWidget> updates = [];
        GameWidget replacement = null;
        first.m_activeCamera = new CallbackCamera(first, () => {
            updates.Add(first);
            if (replacement == null) {
                fixture.Views.RemoveGameWidget(second);
                fixture.Views.Update(0f);
            }
        });
        second.m_activeCamera = new CallbackCamera(second, () => updates.Add(second));
        fixture.Views.GameWidgetRemoved += removed => {
            if (ReferenceEquals(removed, second)) {
                replacement = fixture.AttachView(player);
                replacement.m_activeCamera = new CallbackCamera(replacement, () => updates.Add(replacement));
            }
        };

        fixture.Views.Update(0f);
        Assert.Same(first, Assert.Single(updates));
        Assert.NotNull(replacement);
        Assert.Same(replacement, player.GameWidget);

        fixture.Views.Update(0f);
        Assert.Equal<GameWidget>([first, first, replacement], updates);
    }

    [Fact]
    public void DisposalUnsubscribesFromPlayersAndDrainsEveryView() {
        using ViewsFixture fixture = new();
        GameWidget first = fixture.AttachView(new PlayerData());
        GameWidget second = fixture.AttachView(new PlayerData());
        first.Children.Add(new CountingWidget { ThrowOnDispose = true });
        CountingWidget secondChild = new();
        second.Children.Add(secondChild);
        int notifications = 0;
        fixture.Views.GameWidgetRemoved += removed => {
            notifications++;
            fixture.Views.Dispose();
        };

        Assert.Single(Assert.Throws<AggregateException>(fixture.Views.Dispose).InnerExceptions);

        Assert.Null(GetPlayerEvent(fixture.Players, nameof(SubsystemPlayers.PlayerAdded)));
        Assert.Null(GetPlayerEvent(fixture.Players, nameof(SubsystemPlayers.PlayerRemoved)));
        Assert.Equal(2, notifications);
        Assert.Equal(1, secondChild.DisposeCount);
        Assert.Empty(fixture.Views.GameWidgets);
        Assert.Empty(fixture.Views.GamesWidget.Children);
    }

    [Fact]
    public void RemovingWidgetCanRemoveAnEarlierSiblingFromUpdateCeases() {
        TrackingCanvas parent = new();
        CanvasWidget sibling = new();
        CanvasWidget retained = new();
        bool removedWidgetWasDetached = false;
        CallbackWidget removed = new() { OnUpdateCeases = widget => {
            removedWidgetWasDetached = widget.ParentWidget == null && !parent.Children.Contains(widget);
            parent.Children.Remove(sibling);
        } };
        parent.Children.Add(sibling, removed, retained);

        parent.Children.Remove(removed);

        Assert.True(removedWidgetWasDetached);
        Assert.Null(sibling.ParentWidget);
        Assert.Same(parent, retained.ParentWidget);
        Assert.Same(retained, Assert.Single(parent.Children));
        Assert.Equal<Widget>([sibling, removed], parent.Removed);
    }

    static T CreateWithoutContent<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    static Delegate GetPlayerEvent(SubsystemPlayers players, string name) =>
        (Delegate)typeof(SubsystemPlayers).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(players);

    sealed class ViewsFixture : IDisposable {
        readonly Project m_project = new();
        public readonly SubsystemPlayers Players = new();
        public readonly SubsystemGameWidgets Views = new();

        public ViewsFixture() {
            m_project.RegisterSubsystem(Players);
            m_project.RegisterSubsystem(new SubsystemTerrain());
            m_project.RegisterSubsystem(Views);
            ValuesDictionary values = new();
            values.SetValue("GamesWidget", new GamesWidget());
            Views.Load(values);
        }

        public GameWidget AttachView(PlayerData player) {
            GameWidget view = CreateWithoutContent<GameWidget>();
            typeof(ContainerWidget).GetField(nameof(ContainerWidget.Children))!.SetValue(view, new WidgetsList(view));
            view.PlayerData = player;
            view.SubsystemGameWidgets = Views;
            Views.m_gameWidgets.Add(view);
            Views.GamesWidget.Children.Add(view);
            player.GameWidget = view;
            return view;
        }

        public void Dispose() => m_project.Dispose();
    }

    sealed class TestPlayer : PlayerData {
        public ContainerWidget SpawnDialogViewParent;

        public override void HideSpawnDialog() {
            if (m_spawnDialog != null) {
                SpawnDialogViewParent = GameWidget.ParentWidget;
                m_spawnDialog = null;
            }
        }
    }

    sealed class CountingTarget() : RenderTarget2D(1, 1, 1, ColorFormat.Rgba8888, DepthFormat.None) {
        public int DisposeCount;

        public override void Dispose() {
            DisposeCount++;
            base.Dispose();
        }
    }

    sealed class CountingWidget : CanvasWidget {
        public int DisposeCount;
        public bool ThrowOnDispose;

        public override void Dispose() {
            DisposeCount++;
            if (ThrowOnDispose) {
                throw new InvalidOperationException("Test widget disposal failure.");
            }
            base.Dispose();
        }
    }

    sealed class CallbackCamera(GameWidget view, Action update) : LoadingCamera(view) {
        public override void Update(float dt) => update();
    }

    sealed class CallbackWidget : CanvasWidget {
        public Action<Widget> OnUpdateCeases;

        public override void UpdateCeases() => OnUpdateCeases(this);
    }

    sealed class TrackingCanvas : CanvasWidget {
        public List<Widget> Removed { get; } = [];

        public override void WidgetRemoved(Widget widget) {
            base.WidgetRemoved(widget);
            Removed.Add(widget);
        }
    }
}
