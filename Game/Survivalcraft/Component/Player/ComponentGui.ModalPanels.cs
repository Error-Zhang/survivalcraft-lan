using Engine;

namespace Game;

public partial class ComponentGui {
    public Widget ModalPanelWidget {
        get {
            if (m_modalPanelAnimationData is ModalPanelAnimationData transition) {
                return transition.NewWidget;
            }
            return m_modalPanelContainerWidget?.Children.Count > 0 ? m_modalPanelContainerWidget.Children[0] : null;
        }
        set {
            Widget previous = ModalPanelWidget;
            if (ReferenceEquals(previous, value)) {
                return;
            }

            EndModalPanelAnimation();
            ModalPanelAnimationData transition = new() { OldWidget = previous, NewWidget = value };
            if (previous != null) {
                transition.OldWidgetWasHitTestEnabled = previous.IsHitTestSubtreeEnabled;
                transition.OldWidgetWasUpdateEnabled = previous.IsUpdateEnabled;
                previous.IsHitTestSubtreeEnabled = false;
                previous.IsUpdateEnabled = false;
            }
            m_modalPanelAnimationData = transition;
            if (value != null) {
                value.HorizontalAlignment = WidgetAlignment.Center;
                m_modalPanelContainerWidget.Children.Insert(0, value);
            }
            UpdateModalPanelAnimation();
            m_componentPlayer?.PlayerData?.GameWidget?.Input.Clear();
            m_componentPlayer?.ComponentInput?.SetSplitSourceInventoryAndSlot(null, -1);
            ModsManager.HookAction(nameof(ModLoader.OnModalPanelWidgetSet), loader => {
                loader.OnModalPanelWidgetSet(this, previous, value);
                return false;
            });
        }
    }

    public virtual void UpdateModalPanelAnimation() {
        if (m_modalPanelAnimationData is not ModalPanelAnimationData transition) {
            return;
        }

        transition.Factor += 6f * MathUtils.Min(Time.FrameDuration, 0.1f);
        if (transition.Factor >= 1f) {
            EndModalPanelAnimation();
            return;
        }

        ApplyModalAnimation(transition.OldWidget, 1f - transition.Factor);
        ApplyModalAnimation(transition.NewWidget, transition.Factor);
    }

    static void ApplyModalAnimation(Widget widget, float opacity) {
        if (widget != null) {
            Vector2 center = widget.ActualSize * 0.5f;
            float scale = 0.5f + 0.5f * MathF.Pow(opacity, 0.1f);
            widget.ColorTransform = Color.White * opacity;
            widget.RenderTransform = Matrix.CreateTranslation(-center.X, -center.Y, 0f)
                * Matrix.CreateScale(scale, scale, 1f)
                * Matrix.CreateTranslation(center.X, center.Y, 0f);
        }
    }

    public virtual void EndModalPanelAnimation() {
        if (m_modalPanelAnimationData is not ModalPanelAnimationData transition) {
            return;
        }

        m_modalPanelAnimationData = null;
        if (transition.OldWidget is Widget previous) {
            DetachModalPanel(previous);
            previous.IsHitTestSubtreeEnabled = transition.OldWidgetWasHitTestEnabled;
            previous.IsUpdateEnabled = transition.OldWidgetWasUpdateEnabled;
        }
        if (transition.NewWidget != null) {
            transition.NewWidget.ColorTransform = Color.White;
            transition.NewWidget.RenderTransform = Matrix.Identity;
        }
    }

    void ReleaseModalPanel() {
        Widget active = ModalPanelWidget;
        EndModalPanelAnimation();
        DetachModalPanel(active);
    }

    void DetachModalPanel(Widget widget) {
        if (widget?.ParentWidget != null && widget.ParentWidget == m_modalPanelContainerWidget) {
            m_modalPanelContainerWidget.Children.Remove(widget);
        }
    }
}
