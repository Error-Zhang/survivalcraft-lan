using Engine;
using Game;
using Xunit;

namespace Survivalcraft.UnitTests;

[Collection("Engine dispatcher")]
public sealed class DialogLifecycleTest : IDisposable {
    readonly CanvasWidget m_root = new();

    public DialogLifecycleTest() => Dispatcher.Initialize();

    public void Dispose() {
        try {
            DialogsManager.DismissDialogsOwnedBy(m_root);
        }
        finally {
            Dispatcher.Shutdown();
        }
    }

    [Fact]
    public void ReopeningFromHiddenNotificationReusesTheClosingCover() {
        Dialog dialog = new();
        DialogsManager.ShowDialog(m_root, dialog);
        Widget cover = GetCover(m_root, dialog);
        int notifications = 0;
        bool? activeWhileNotifying = null;

        void Reopen(Dialog hidden) {
            if (hidden == dialog) {
                notifications++;
                DialogsManager.ShowDialog(m_root, dialog);
                activeWhileNotifying = DialogsManager.HasDialogs(m_root);
            }
        }

        DialogsManager.DialogHidden += Reopen;
        try {
            DialogsManager.HideDialog(dialog);
        }
        finally {
            DialogsManager.DialogHidden -= Reopen;
        }

        Assert.Equal(1, notifications);
        Assert.Equal(false, activeWhileNotifying);
        Assert.True(DialogsManager.HasDialogs(m_root));
        Assert.Same(dialog, Assert.Single(DialogsManager.Dialogs.Where(candidate => candidate == dialog)));
        Assert.Same(cover, GetCover(m_root, dialog));
    }

    [Fact]
    public void ReopeningUnderAnotherParentDetachesThePreviousCover() {
        CanvasWidget first = new();
        CanvasWidget second = new();
        m_root.Children.Add(first, second);
        Dialog dialog = new();
        DialogsManager.ShowDialog(first, dialog);
        Widget previousCover = GetCover(first, dialog);
        DialogsManager.HideDialog(dialog);
        Assert.True(DialogsManager.HasDialogsOrAnimations(first));

        DialogsManager.ShowDialog(second, dialog);

        Assert.Empty(first.Children);
        Assert.Null(previousCover.ParentWidget);
        Assert.False(DialogsManager.HasDialogsOrAnimations(first));
        Assert.True(DialogsManager.HasDialogs(second));
        Assert.NotSame(previousCover, GetCover(second, dialog));
    }

    [Fact]
    public void UpdateCleanlyDetachesCoverWhenDialogWasRemovedExternally() {
        Dialog dialog = new();
        DialogsManager.ShowDialog(m_root, dialog);
        Widget cover = GetCover(m_root, dialog);
        m_root.Children.Remove(dialog);
        Assert.Same(cover, Assert.Single(m_root.Children));

        DialogsManager.Update();

        Assert.Empty(m_root.Children);
        Assert.Null(cover.ParentWidget);
        Assert.False(DialogsManager.HasDialogAnimation(dialog));
        Assert.DoesNotContain(dialog, DialogsManager.Dialogs);
    }

    [Fact]
    public void DismissOwnedDialogsClearsOnlyTheSpecifiedSubtree() {
        CanvasWidget owner = new();
        CanvasWidget nested = new();
        CanvasWidget sibling = new();
        m_root.Children.Add(owner, sibling);
        owner.Children.Add(nested);
        Dialog active = new();
        Dialog closing = new();
        Dialog outside = new();
        DialogsManager.ShowDialog(owner, active);
        DialogsManager.ShowDialog(nested, closing);
        DialogsManager.ShowDialog(sibling, outside);
        Widget outsideCover = GetCover(sibling, outside);
        DialogsManager.HideDialog(closing);

        DialogsManager.DismissDialogsOwnedBy(owner);

        Assert.Same(nested, Assert.Single(owner.Children));
        Assert.Empty(nested.Children);
        Assert.Null(active.ParentWidget);
        Assert.Null(closing.ParentWidget);
        Assert.False(DialogsManager.HasDialogAnimation(active));
        Assert.False(DialogsManager.HasDialogAnimation(closing));
        Assert.True(DialogsManager.HasDialogs(sibling));
        Assert.Same(outsideCover, GetCover(sibling, outside));
    }

    [Fact]
    public void WorkerShowAndHideWaitForMainThreadDispatch() {
        Dialog dialog = new();
        RunOnWorker(() => DialogsManager.ShowDialog(m_root, dialog));
        Assert.Empty(m_root.Children);

        Dispatcher.ExecuteActionsOnCurrentThread();
        Assert.True(DialogsManager.HasDialogs(m_root));
        Widget cover = GetCover(m_root, dialog);

        RunOnWorker(() => DialogsManager.HideDialog(dialog));
        Assert.True(DialogsManager.HasDialogs(m_root));

        Dispatcher.ExecuteActionsOnCurrentThread();
        Assert.False(DialogsManager.HasDialogs(m_root));
        Assert.True(DialogsManager.HasDialogAnimation(dialog));
        Assert.Same(cover, GetCover(m_root, dialog));
    }

    static Widget GetCover(CanvasWidget parent, Dialog dialog) {
        int index = parent.Children.IndexOf(dialog);
        Assert.True(index > 0);
        return Assert.IsAssignableFrom<RectangleWidget>(parent.Children[index - 1]);
    }

    static void RunOnWorker(Action action) {
        Exception failure = null;
        Thread worker = new(() => failure = Record.Exception(action)) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(failure);
    }
}
