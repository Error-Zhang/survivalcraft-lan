using Engine;

namespace Game;

public static class DialogsManager {
    sealed class CoverWidget : RectangleWidget { }

    sealed class AnimationData(ContainerWidget parent) {
        public ContainerWidget Parent { get; } = parent;
        public float Factor;
        public bool Closing;
        public CoverWidget Cover { get; } = new() { OutlineColor = Color.Transparent, FillColor = new Color(0, 0, 0, 192), IsHitTestVisible = true };
    }

    static readonly Dictionary<Dialog, AnimationData> m_animations = [];
    static readonly List<Dialog> m_dialogs = [];
    static readonly List<Dialog> m_completed = [];
    static readonly Queue<Action> m_pending = new();
    static bool m_mutating;

    public static ReadOnlyList<Dialog> Dialogs => new(m_dialogs);

    public static event Action<Dialog> DialogHidden;

    public static void Confirm(string msg, Action<MessageDialogButton> clickEvent, ContainerWidget parentWidget = null) {
        MessageDialog dialog = null;
        dialog = new MessageDialog("提示", msg, LanguageControl.Yes, LanguageControl.No, button => {
            HideDialog(dialog);
            clickEvent(button);
        });
        ShowDialog(parentWidget, dialog);
    }

    public static void Alert(string title, string message, ContainerWidget parentWidget = null) =>
        ShowDialog(parentWidget, new MessageDialog(title, message, LanguageControl.Ok, null, null));

    public static void Alert(string message, ContainerWidget parentWidget = null) =>
        Alert(string.Empty, message, parentWidget);

    public static bool HasDialogs(Widget parentWidget) {
        Widget parent = parentWidget ?? ScreensManager.CurrentScreen ?? (Widget)ScreensManager.RootWidget;
        foreach (Dialog dialog in m_dialogs) {
            if (dialog.ParentWidget == parent) {
                return true;
            }
        }
        return false;
    }

    public static bool HasDialogsOrAnimations(Widget parentWidget) {
        Widget parent = parentWidget ?? ScreensManager.CurrentScreen ?? (Widget)ScreensManager.RootWidget;
        foreach (AnimationData animation in m_animations.Values) {
            if (animation.Parent == parent) {
                return true;
            }
        }
        return false;
    }

    internal static bool HasDialogAnimation(Dialog dialog) => m_animations.ContainsKey(dialog);

    public static void ShowDialog(ContainerWidget parentWidget, MessageDialog dialog) {
        ShowDialog(parentWidget, (Dialog)dialog);
        if (dialog?.m_largeLabelWidget != null) {
            Log.Verbose($"Dialog shown: {dialog.m_largeLabelWidget.Text}");
        }
    }

    public static void ShowDialog(ContainerWidget parentWidget, Dialog dialog) =>
        Dispatcher.Dispatch(() => RunMutation(() => ShowCore(parentWidget, dialog)));

    static void ShowCore(ContainerWidget parent, Dialog dialog) {
        ModsManager.HookAction(nameof(ModLoader.OnShowDialog), loader => {
            loader.OnShowDialog(ref parent, ref dialog);
            return false;
        });
        if (dialog == null) {
            return;
        }

        parent ??= ScreensManager.CurrentScreen ?? ScreensManager.RootWidget;
        if (parent == null) {
            return;
        }

        if (m_animations.TryGetValue(dialog, out AnimationData existing)) {
            if (existing.Parent == parent && dialog.ParentWidget == parent && existing.Cover.ParentWidget == parent) {
                if (existing.Closing) {
                    existing.Closing = false;
                    m_dialogs.Add(dialog);
                    dialog.WidgetsHierarchyInput = null;
                    dialog.Input.Clear();
                }
                return;
            }
            DetachDialog(dialog, existing);
        }

        dialog.ParentWidget?.Children.Remove(dialog);
        AnimationData animation = new(parent);
        try {
            parent.Children.Add(animation.Cover);
            parent.Children.Add(dialog);
            dialog.WidgetsHierarchyInput = null;
            UpdateDialog(dialog, animation);
            dialog.Input.Clear();
            m_animations.Add(dialog, animation);
            m_dialogs.Add(dialog);
        }
        catch {
            DetachDialog(dialog, animation);
            throw;
        }
    }

    public static void HideDialog(Dialog dialog) => Dispatcher.Dispatch(() => RunMutation(() => HideCore(dialog)));

    static void HideCore(Dialog dialog) {
        ModsManager.HookAction(nameof(ModLoader.OnHideDialog), loader => {
            loader.OnHideDialog(ref dialog);
            return false;
        });
        if (dialog == null || !m_animations.TryGetValue(dialog, out AnimationData animation) || animation.Closing) {
            return;
        }

        animation.Closing = true;
        m_dialogs.Remove(dialog);
        dialog.ParentWidget?.Input.Clear();
        dialog.WidgetsHierarchyInput = new WidgetInput(WidgetInputDevice.None);
        NotifyHidden(dialog);
    }

    public static void HideAllDialogs() => Dispatcher.Dispatch(() => RunMutation(() => {
        foreach (Dialog dialog in m_dialogs.ToArray()) {
            HideCore(dialog);
        }
    }));

    internal static void DismissDialogsOwnedBy(Widget ancestor) {
        List<(Dialog Dialog, AnimationData Animation)> owned = null;
        foreach ((Dialog dialog, AnimationData animation) in m_animations) {
            for (Widget owner = animation.Parent; owner != null; owner = owner.ParentWidget) {
                if (owner == ancestor) {
                    (owned ??= []).Add((dialog, animation));
                    break;
                }
            }
        }
        if (owned == null) {
            return;
        }

        RunMutation(() => {
            foreach ((Dialog dialog, AnimationData animation) in owned) {
                if (m_animations.TryGetValue(dialog, out AnimationData current) && current == animation) {
                    DetachDialog(dialog, animation);
                    if (!animation.Closing) {
                        NotifyHidden(dialog);
                    }
                }
            }
        });
    }

    static void NotifyHidden(Dialog dialog) {
        foreach (Action<Dialog> handler in Delegate.EnumerateInvocationList(DialogHidden)) {
            try {
                handler(dialog);
            }
            catch (Exception error) {
                Log.Error(error);
            }
        }
    }

    static void RunMutation(Action operation) {
        m_pending.Enqueue(operation);
        if (m_mutating) {
            return;
        }
        m_mutating = true;
        try {
            const int maximumOperations = 64;
            for (int count = 0; count < maximumOperations && m_pending.TryDequeue(out Action next); count++) {
                next();
            }
        }
        finally {
            m_mutating = false;
        }
    }

    public static void Update() {
        if (m_animations.Count > 0 || m_pending.Count > 0) {
            RunMutation(AdvanceAnimations);
        }
    }

    static void AdvanceAnimations() {
        try {
            foreach ((Dialog dialog, AnimationData animation) in m_animations) {
                if (dialog.ParentWidget != animation.Parent || animation.Cover.ParentWidget != animation.Parent) {
                    m_completed.Add(dialog);
                    continue;
                }
                float step = 6f * Time.FrameDuration;
                animation.Factor = Math.Clamp(animation.Factor + (animation.Closing ? -step : step), 0f, 1f);
                if (animation.Closing && animation.Factor == 0f) {
                    m_completed.Add(dialog);
                }
                else {
                    UpdateDialog(dialog, animation);
                }
            }
            foreach (Dialog dialog in m_completed) {
                AnimationData animation = m_animations[dialog];
                DetachDialog(dialog, animation);
                if (!animation.Closing) {
                    NotifyHidden(dialog);
                }
            }
        }
        finally {
            m_completed.Clear();
        }
    }

    static void DetachDialog(Dialog dialog, AnimationData animation) {
        m_dialogs.Remove(dialog);
        m_animations.Remove(dialog);
        try {
            if (dialog.ParentWidget == animation.Parent) {
                animation.Parent.Children.Remove(dialog);
            }
        }
        finally {
            animation.Cover.ParentWidget?.Children.Remove(animation.Cover);
        }
    }

    static void UpdateDialog(Dialog dialog, AnimationData animation) {
        if (animation.Factor < 1f) {
            float scale = 0.75f + 0.25f * MathF.Pow(animation.Factor, 0.25f);
            Vector2 center = dialog.ActualSize * 0.5f;
            dialog.RenderTransform = Matrix.CreateTranslation(-center.X, -center.Y, 0f)
                * Matrix.CreateScale(scale, scale, 1f)
                * Matrix.CreateTranslation(center.X, center.Y, 0f);
        }
        else {
            dialog.RenderTransform = Matrix.Identity;
        }
        Color color = Color.White * animation.Factor;
        dialog.ColorTransform = color;
        animation.Cover.ColorTransform = color;
    }
}
