using Engine;

namespace Game {
    public partial class ComponentGui {
        LabelWidget m_largeMessageLabel;
        LabelWidget m_smallMessageLabel;
        ComponentRider m_mountCandidateRider;
        bool m_hasNearbyMount;

        public virtual void UpdateSidePanelsAnimation() {
            float num = MathUtils.Min(Time.FrameDuration, 0.1f);
            float targetSidePanelsFactor = ShowTouchWidget || ModalPanelWidget != null ? 0f : 1f;
            float x = targetSidePanelsFactor - m_sidePanelsFactor;
            if (MathF.Abs(x) > 0.01f) {
                m_sidePanelsFactor += Math.Clamp(12f * MathUtils.PowSign(x, 0.75f) * num, 0f - MathF.Abs(x), MathF.Abs(x));
            }
            else {
                m_sidePanelsFactor = targetSidePanelsFactor;
            }
            m_leftControlsContainerWidget.RenderTransform = Matrix.CreateTranslation(
                (m_leftControlsContainerWidget.ActualSize.X + m_componentPlayer.GuiWidget.MarginLeft / ScreensManager.FinalUiScale) * (0f - m_sidePanelsFactor),
                0f,
                0f
            );
            m_rightControlsContainerWidget.RenderTransform = Matrix.CreateTranslation(
                (m_rightControlsContainerWidget.ActualSize.X + m_componentPlayer.GuiWidget.MarginRight / ScreensManager.FinalUiScale) * m_sidePanelsFactor,
                0f,
                0f
            );
        }

        public virtual void UpdateWidgets() {
            ComponentRider componentRider = m_componentPlayer.ComponentRider;
            ComponentSleep componentSleep = m_componentPlayer.ComponentSleep;
            UpdateSidePanelsAnimation();
            if (m_modalPanelAnimationData != null) {
                UpdateModalPanelAnimation();
            }
            UpdateLargeMessage(Time.RealTime);

            ControlsContainerWidget.IsVisible = m_componentPlayer.PlayerData.IsReadyForPlaying
                && m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled
                && componentSleep.SleepFactor <= 0f;
            bool showTouchWidget = ShowTouchWidget;
            bool showTouchPads = showTouchWidget && !SettingsManager.HideMoveLookPads;
            m_moveRectangleContainerWidget.IsVisible = showTouchPads;
            m_lookRectangleContainerWidget.IsVisible = showTouchPads
                && (SettingsManager.LookControlMode == LookControlMode.Pad || SettingsManager.MoveControlMode != MoveControlMode.Buttons);
            MoveRoseWidget.IsVisible = showTouchWidget;
            m_moreContentsWidget.IsVisible = m_moreButtonWidget.IsChecked;
            m_moveButtonsContainerWidget.IsVisible = SettingsManager.MoveControlMode == MoveControlMode.Buttons;
            m_movePadContainerWidget.IsVisible = SettingsManager.MoveControlMode == MoveControlMode.Pad;
            if (SettingsManager.LeftHandedLayout) {
                m_moveContainerWidget.HorizontalAlignment = WidgetAlignment.Far;
                m_lookContainerWidget.HorizontalAlignment = WidgetAlignment.Near;
                m_moveRectangleWidget.FlipHorizontal = true;
                m_lookRectangleWidget.FlipHorizontal = false;
            }
            else {
                m_moveContainerWidget.HorizontalAlignment = WidgetAlignment.Near;
                m_lookContainerWidget.HorizontalAlignment = WidgetAlignment.Far;
                m_moveRectangleWidget.FlipHorizontal = false;
                m_lookRectangleWidget.FlipHorizontal = true;
            }
            m_moveContainerWidget.Margin = new Vector2(SettingsManager.MoveWidgetMarginX, SettingsManager.MoveWidgetMarginY)
                * ControlsContainerWidget.ActualSize;
            m_precipitationButtonWidget.IsChecked = m_subsystemWeather.IsPrecipitationStarted;
            m_fogButtonWidget.IsChecked = m_subsystemWeather.IsFogStarted;
            m_crouchButtonWidget.IsChecked = m_componentPlayer.ComponentBody.TargetCrouchFactor > 0f;
            m_creativeFlyButtonWidget.IsChecked = m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled;
            m_inventoryButtonWidget.IsChecked = IsInventoryVisible();
            m_clothingButtonWidget.IsChecked = IsClothingVisible();
            bool canEdit = IsActiveSlotEditable() || m_componentPlayer.ComponentBlockHighlight.NearbyEditableCell.HasValue;
            UpdateContextButtons(componentRider, canEdit, Time.FrameStartTime);
            if (!m_componentPlayer.IsAddedToProject
                || m_componentPlayer.ComponentHealth.Health == 0f
                || componentSleep.IsSleeping
                || m_componentPlayer.ComponentSickness.IsPuking) {
                ModalPanelWidget = null;
            }
            if (m_componentPlayer.ComponentSickness.IsSick) {
                HealthBarWidget.LitBarColor = new Color(166, 175, 103);
            }
            else {
                HealthBarWidget.LitBarColor = m_componentPlayer.ComponentFlu.HasFlu
                    ? new Color(0, 48, 255)
                    : new Color(224, 24, 0);
            }
        }


        internal void UpdateContextButtons(ComponentRider rider, bool canEdit, double time) {
            bool mounted = rider?.Mount != null;
            if (canEdit || mounted || rider == null) {
                m_mountCandidateRider = null;
                m_hasNearbyMount = false;
            }
            else if (m_mountCandidateRider != rider || time - m_lastMountableCreatureSearchTime > 0.5) {
                m_lastMountableCreatureSearchTime = time;
                m_mountCandidateRider = rider;
                m_hasNearbyMount = rider.FindNearestMount() != null;
            }

            m_mountButtonWidget.IsChecked = mounted;
            m_mountButtonWidget.IsVisible = !canEdit && (mounted || m_hasNearbyMount);
            m_crouchButtonWidget.IsVisible = !canEdit && !m_mountButtonWidget.IsVisible;
            m_editItemButton.IsVisible = canEdit;
        }

        void UpdateLargeMessage(double time) {
            Message message = m_message;
            bool visible = message != null && time >= message.StartTime && time < message.StartTime + message.Duration;
            m_largeMessageWidget.IsVisible = visible;
            if (!visible) {
                if (message != null && time >= message.StartTime + message.Duration) {
                    m_message = null;
                }
                return;
            }

            m_largeMessageLabel.Text = message.LargeText;
            m_smallMessageLabel.Text = message.SmallText;
            m_largeMessageLabel.IsVisible = !string.IsNullOrEmpty(message.LargeText);
            m_smallMessageLabel.IsVisible = !string.IsNullOrEmpty(message.SmallText);
            float opacity = (float)Math.Min(
                MathUtils.Saturate(2.0 * (time - message.StartTime)),
                MathUtils.Saturate(2.0 * (message.StartTime + message.Duration - time))
            );
            Color color = new(opacity, opacity, opacity, opacity);
            m_largeMessageLabel.Color = color;
            m_smallMessageLabel.Color = color;
        }
    }
}
