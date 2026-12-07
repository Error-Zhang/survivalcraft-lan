using Engine;
using GameEntitySystem;
using System;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("Gui")]
    public partial class ComponentGui : Component, IUpdateable, IDrawable {
        public class ModalPanelAnimationData {
            public Widget NewWidget;

            public Widget OldWidget;

            internal bool OldWidgetWasHitTestEnabled;

            internal bool OldWidgetWasUpdateEnabled;

            public float Factor;
        }

        public class Message {
            public string LargeText;

            public string SmallText;

            public double StartTime;

            public float Duration;
        }

        public static string fName = "ComponentGui";

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemAudio m_subsystemAudio;

        public SubsystemTimeOfDay m_subsystemTimeOfDay;

        public SubsystemTerrain m_subsystemTerrain;

        public SubsystemSky m_subsystemSky;

        public SubsystemWeather m_subsystemWeather;

        public SubsystemBlockBehaviors m_subsystemBlockBehaviors;

        public ComponentPlayer m_componentPlayer;

        public ContainerWidget m_leftControlsContainerWidget;

        public ContainerWidget m_rightControlsContainerWidget;

        public ContainerWidget m_moveContainerWidget;

        public ContainerWidget m_lookContainerWidget;

        public RectangleWidget m_moveRectangleWidget;

        public RectangleWidget m_lookRectangleWidget;

        public ContainerWidget m_moveRectangleContainerWidget;

        public ContainerWidget m_lookRectangleContainerWidget;

        public ContainerWidget m_movePadContainerWidget;

        public ContainerWidget m_lookPadContainerWidget;

        public ContainerWidget m_moveButtonsContainerWidget;

        public ContainerWidget m_modalPanelContainerWidget;

        public ContainerWidget m_largeMessageWidget;

        public MessageWidget m_messageWidget;

        public ButtonWidget m_backButtonWidget;

        public ButtonWidget m_inventoryButtonWidget;

        public ButtonWidget m_clothingButtonWidget;

        public ButtonWidget m_moreButtonWidget;

        public Widget m_moreContentsWidget;

        public ButtonWidget m_lightningButtonWidget;

        public ButtonWidget m_precipitationButtonWidget;

        public ButtonWidget m_fogButtonWidget;

        public ButtonWidget m_photoButtonWidget;

        public ButtonWidget m_helpButtonWidget;

        public ButtonWidget m_timeOfDayButtonWidget;

        public ButtonWidget m_cameraButtonWidget;

        public ButtonWidget m_creativeFlyButtonWidget;

        public ButtonWidget m_crouchButtonWidget;

        public ButtonWidget m_mountButtonWidget;

        public ButtonWidget m_editItemButton;

        public float m_sidePanelsFactor;

        public ModalPanelAnimationData m_modalPanelAnimationData;

        public Message m_message;

        public KeyboardHelpDialog m_keyboardHelpDialog;

        public GamepadHelpDialog m_gamepadHelpDialog;

        public double m_lastMountableCreatureSearchTime;

        public bool m_keyboardHelpMessageShown;

        public bool m_gamepadHelpMessageShown;

        public static Func<Widget> OpenClothingWidget;

        public ComponentInput m_componentInput;


        public GameWidget GameWidget { get; set; }

        public ContainerWidget ControlsContainerWidget { get; set; }

        public TouchInputWidget ViewWidget { get; set; }

        public TouchInputWidget MoveWidget { get; set; }

        public MoveRoseWidget MoveRoseWidget { get; set; }

        public TouchInputWidget LookWidget { get; set; }

        public ShortInventoryWidget ShortInventoryWidget { get; set; }

        public ValueBarWidget HealthBarWidget { get; set; }

        public ValueBarWidget FoodBarWidget { get; set; }

        public ValueBarWidget TemperatureBarWidget { get; set; }

        public LabelWidget LevelLabelWidget { get; set; }

        public virtual bool ShowTouchWidget => m_componentPlayer.ComponentInput.IsControlledByTouch;

        public int CloseTime;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public int[] DrawOrders => [9];

        public virtual void DisplayLargeMessage(string largeText, string smallText, float duration, float delay) {
            m_message = new Message { LargeText = largeText, SmallText = smallText, Duration = duration, StartTime = Time.RealTime + delay };
        }

        public virtual void DisplaySmallMessage(string text, Color color, bool blinking, bool playNotificationSound) {
            bool skip = false;
            ModsManager.HookAction(
                "DisplaySmallMessage",
                modLoader => {
                    modLoader.DisplaySmallMessage(this, ref text, ref color, ref blinking, ref playNotificationSound, out bool Skip);
                    skip |= Skip;
                    return false;
                }
            );
            if (skip) {
                return;
            }
            MessageWidget.Message message = new(text, color, blinking);
            DisplaySmallMessage(message, playNotificationSound);
        }

        // ReSharper disable MethodOverloadWithOptionalParameter
        public virtual void DisplaySmallMessage(string text, Color color, bool blinking, bool playNotificationSound, float fontScale = 1f) {
            // ReSharper restore MethodOverloadWithOptionalParameter
            MessageWidget.Message message = new(text, color, blinking, fontScale);
            DisplaySmallMessage(message, playNotificationSound);
        }

        /// <summary>
        ///     模组如果需要自定义类型的DisplaySmallMessage，比如彩虹渐变色的Message，可以自己建立对应的Message类型，并调用这个方法
        /// </summary>
        /// <param name="message"></param>
        /// <param name="playNotificationSound"></param>
        public virtual void DisplaySmallMessage(MessageWidget.Message message, bool playNotificationSound) {
            m_messageWidget.DisplayMessage(message);
            if (playNotificationSound) {
                m_subsystemAudio.PlaySound("Audio/UI/Message", 1f, 0f, 0f, 0f);
            }
        }

        public virtual bool IsGameMenuDialogVisible() {
            foreach (Dialog dialog in DialogsManager.Dialogs) {
                if (dialog.ParentWidget == m_componentPlayer.GuiWidget
                    && dialog is GameMenuDialog) {
                    return true;
                }
            }
            return false;
        }

        public virtual void Update(float dt) {
            HandleInput();
            UpdateWidgets();
            ModsManager.HookAction(
                "GuiUpdate",
                modLoader => {
                    modLoader.GuiUpdate(this);
                    return false;
                }
            );
        }

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemTimeOfDay = Project.FindSubsystem<SubsystemTimeOfDay>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemWeather = Project.FindSubsystem<SubsystemWeather>(true);
            m_subsystemBlockBehaviors = Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            m_componentPlayer = Entity.FindComponent<ComponentPlayer>(true);
            m_componentInput = Entity.FindComponent<ComponentInput>();
            GameWidget = m_componentPlayer.GameWidget;
            ContainerWidget guiWidget = m_componentPlayer.GuiWidget;
            m_backButtonWidget = guiWidget.Children.Find<ButtonWidget>("BackButton");
            m_inventoryButtonWidget = guiWidget.Children.Find<ButtonWidget>("InventoryButton");
            m_clothingButtonWidget = guiWidget.Children.Find<ButtonWidget>("ClothingButton");
            m_moreButtonWidget = guiWidget.Children.Find<ButtonWidget>("MoreButton");
            m_moreContentsWidget = guiWidget.Children.Find<Widget>("MoreContents");
            m_helpButtonWidget = guiWidget.Children.Find<ButtonWidget>("HelpButton");
            m_photoButtonWidget = guiWidget.Children.Find<ButtonWidget>("PhotoButton");
            m_lightningButtonWidget = guiWidget.Children.Find<ButtonWidget>("LightningButton");
            m_precipitationButtonWidget = guiWidget.Children.Find<ButtonWidget>("PrecipitationButton");
            m_fogButtonWidget = guiWidget.Children.Find<ButtonWidget>("FogButton");
            m_timeOfDayButtonWidget = guiWidget.Children.Find<ButtonWidget>("TimeOfDayButton");
            m_cameraButtonWidget = guiWidget.Children.Find<ButtonWidget>("CameraButton");
            m_creativeFlyButtonWidget = guiWidget.Children.Find<ButtonWidget>("CreativeFlyButton");
            m_crouchButtonWidget = guiWidget.Children.Find<ButtonWidget>("CrouchButton");
            m_mountButtonWidget = guiWidget.Children.Find<ButtonWidget>("MountButton");
            m_editItemButton = guiWidget.Children.Find<ButtonWidget>("EditItemButton");
            MoveWidget = guiWidget.Children.Find<TouchInputWidget>("Move");
            MoveRoseWidget = guiWidget.Children.Find<MoveRoseWidget>("MoveRose");
            LookWidget = guiWidget.Children.Find<TouchInputWidget>("Look");
            ViewWidget = m_componentPlayer.ViewWidget;
            HealthBarWidget = guiWidget.Children.Find<ValueBarWidget>("HealthBar");
            FoodBarWidget = guiWidget.Children.Find<ValueBarWidget>("FoodBar");
            TemperatureBarWidget = guiWidget.Children.Find<ValueBarWidget>("TemperatureBar");
            LevelLabelWidget = guiWidget.Children.Find<LabelWidget>("LevelLabel");
            m_modalPanelContainerWidget = guiWidget.Children.Find<ContainerWidget>("ModalPanelContainer");
            ControlsContainerWidget = guiWidget.Children.Find<ContainerWidget>("ControlsContainer");
            m_leftControlsContainerWidget = guiWidget.Children.Find<ContainerWidget>("LeftControlsContainer");
            m_rightControlsContainerWidget = guiWidget.Children.Find<ContainerWidget>("RightControlsContainer");
            m_moveContainerWidget = guiWidget.Children.Find<ContainerWidget>("MoveContainer");
            m_lookContainerWidget = guiWidget.Children.Find<ContainerWidget>("LookContainer");
            m_moveRectangleWidget = guiWidget.Children.Find<RectangleWidget>("MoveRectangle");
            m_lookRectangleWidget = guiWidget.Children.Find<RectangleWidget>("LookRectangle");
            m_moveRectangleContainerWidget = guiWidget.Children.Find<ContainerWidget>("MoveRectangleContainer");
            m_lookRectangleContainerWidget = guiWidget.Children.Find<ContainerWidget>("LookRectangleContainer");
            m_moveRectangleWidget = guiWidget.Children.Find<RectangleWidget>("MoveRectangle");
            m_lookRectangleWidget = guiWidget.Children.Find<RectangleWidget>("LookRectangle");
            m_movePadContainerWidget = guiWidget.Children.Find<ContainerWidget>("MovePadContainer");
            m_lookPadContainerWidget = guiWidget.Children.Find<ContainerWidget>("LookPadContainer");
            m_moveButtonsContainerWidget = guiWidget.Children.Find<ContainerWidget>("MoveButtonsContainer");
            ShortInventoryWidget = guiWidget.Children.Find<ShortInventoryWidget>("ShortInventory");
            m_largeMessageWidget = guiWidget.Children.Find<ContainerWidget>("LargeMessage");
            m_messageWidget = guiWidget.Children.Find<MessageWidget>("Message");
            m_keyboardHelpMessageShown = valuesDictionary.GetValue<bool>("KeyboardHelpMessageShown");
            m_gamepadHelpMessageShown = valuesDictionary.GetValue<bool>("GamepadHelpMessageShown");
            WorldSettings worldSettings = m_subsystemGameInfo.WorldSettings;
            GameMode gameMode = worldSettings.GameMode;
            bool isCreative = gameMode == GameMode.Creative;
            m_creativeFlyButtonWidget.IsVisible = isCreative;
            m_timeOfDayButtonWidget.IsVisible = isCreative;
            m_lightningButtonWidget.IsVisible = isCreative;
            m_precipitationButtonWidget.IsVisible = isCreative && worldSettings.AreWeatherEffectsEnabled;
            m_fogButtonWidget.IsVisible = isCreative && worldSettings.AreWeatherEffectsEnabled;
            //启动冒险模式
            bool adventureEnabled = worldSettings.AreAdventureSurvivalMechanicsEnabled;
            HealthBarWidget.IsVisible = !isCreative;
            FoodBarWidget.IsVisible = !isCreative && adventureEnabled;
            TemperatureBarWidget.IsVisible = !isCreative && adventureEnabled;
            LevelLabelWidget.IsVisible = !isCreative && adventureEnabled;
        }

        public override void Save(ValuesDictionary valuesDictionary, EntityToIdMap entityToIdMap) {
            valuesDictionary.SetValue("KeyboardHelpMessageShown", m_keyboardHelpMessageShown);
            valuesDictionary.SetValue("GamepadHelpMessageShown", m_gamepadHelpMessageShown);
        }

        public override void OnEntityAdded() {
            ShortInventoryWidget.AssignComponents(m_componentPlayer.ComponentMiner.Inventory);
        }

        public override void OnEntityRemoved() {
            ReleaseModalPanel();
            ShortInventoryWidget?.AssignComponents(null);
            m_message = null;
        }

        public override void Dispose() {
            ReleaseModalPanel();
            m_keyboardHelpDialog = null;
            if (ShortInventoryWidget != null) {
                ShortInventoryWidget.AssignComponents(null);
            }
        }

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
            //ComponentInput componentInput = m_componentPlayer.ComponentInput;
            //WorldSettings worldSettings = m_subsystemGameInfo.WorldSettings;
            //GameMode gameMode = worldSettings.GameMode;
            UpdateSidePanelsAnimation();
            if (m_modalPanelAnimationData != null) {
                UpdateModalPanelAnimation();
            }
            if (m_message != null) {
                double realTime = Time.RealTime;
                m_largeMessageWidget.IsVisible = true;
                LabelWidget labelWidget = m_largeMessageWidget.Children.Find<LabelWidget>("LargeLabel");
                LabelWidget labelWidget2 = m_largeMessageWidget.Children.Find<LabelWidget>("SmallLabel");
                labelWidget.Text = m_message.LargeText;
                labelWidget2.Text = m_message.SmallText;
                labelWidget.IsVisible = !string.IsNullOrEmpty(m_message.LargeText);
                labelWidget2.IsVisible = !string.IsNullOrEmpty(m_message.SmallText);
                float num = (float)Math.Min(
                    MathUtils.Saturate(2.0 * (realTime - m_message.StartTime)),
                    MathUtils.Saturate(2.0 * (m_message.StartTime + m_message.Duration - realTime))
                );
                labelWidget.Color = new Color(num, num, num, num);
                labelWidget2.Color = new Color(num, num, num, num);
                if (Time.RealTime > m_message.StartTime + m_message.Duration) {
                    m_message = null;
                }
            }
            else {
                m_largeMessageWidget.IsVisible = false;
            }
            ControlsContainerWidget.IsVisible = m_componentPlayer.PlayerData.IsReadyForPlaying
                && m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled
                && componentSleep.SleepFactor <= 0f;
            m_moveRectangleContainerWidget.IsVisible = !SettingsManager.HideMoveLookPads && ShowTouchWidget;
            m_lookRectangleContainerWidget.IsVisible = !SettingsManager.HideMoveLookPads && ShowTouchWidget && (SettingsManager.LookControlMode == LookControlMode.Pad || SettingsManager.MoveControlMode != MoveControlMode.Buttons);
            //m_lookPadContainerWidget.IsVisible = SettingsManager.LookControlMode != LookControlMode.SplitTouch;
            MoveRoseWidget.IsVisible = ShowTouchWidget;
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
            if (IsActiveSlotEditable()
                || m_componentPlayer.ComponentBlockHighlight.NearbyEditableCell.HasValue) {
                m_crouchButtonWidget.IsVisible = false;
                m_mountButtonWidget.IsVisible = false;
                m_editItemButton.IsVisible = true;
            }
            else if (componentRider != null
                && componentRider.Mount != null) {
                m_crouchButtonWidget.IsVisible = false;
                m_mountButtonWidget.IsChecked = true;
                m_mountButtonWidget.IsVisible = true;
                m_editItemButton.IsVisible = false;
            }
            else {
                m_mountButtonWidget.IsChecked = false;
                if (componentRider != null
                    && Time.FrameStartTime - m_lastMountableCreatureSearchTime > 0.5) {
                    m_lastMountableCreatureSearchTime = Time.FrameStartTime;
                    if (componentRider.FindNearestMount() != null) {
                        m_crouchButtonWidget.IsVisible = false;
                        m_mountButtonWidget.IsVisible = true;
                        m_editItemButton.IsVisible = false;
                    }
                    else {
                        m_crouchButtonWidget.IsVisible = true;
                        m_mountButtonWidget.IsVisible = false;
                        m_editItemButton.IsVisible = false;
                    }
                }
            }
            if (!m_componentPlayer.IsAddedToProject
                || m_componentPlayer.ComponentHealth.Health == 0f
                || componentSleep.IsSleeping
                || m_componentPlayer.ComponentSickness.IsPuking) {
                ModalPanelWidget = null;
            }
            if (m_componentPlayer.ComponentSickness.IsSick) {
                m_componentPlayer.ComponentGui.HealthBarWidget.LitBarColor = new Color(166, 175, 103);
            }
            else {
                m_componentPlayer.ComponentGui.HealthBarWidget.LitBarColor = m_componentPlayer.ComponentFlu.HasFlu
                    ? new Color(0, 48, 255)
                    : new Color(224, 24, 0);
            }
        }

        public virtual bool IsClothingVisible() => ModalPanelWidget is ClothingWidget;

        public virtual bool IsInventoryVisible() {
            if (ModalPanelWidget != null) {
                return !IsClothingVisible();
            }
            return false;
        }

        public virtual bool IsActiveSlotEditable() => TryGetEditableInventorySlot(out _, out _, out _);

        public virtual void Draw(Camera camera, int drawOrder) {
            ModsManager.HookAction(
                "GuiDraw",
                modloader => {
                    modloader.GuiDraw(this, camera, drawOrder);
                    return false;
                }
            );
        }
    }
}


