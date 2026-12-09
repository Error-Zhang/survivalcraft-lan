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

        public ValueBarWidget WaterBarWidget { get; set; }

        public ValueBarWidget TemperatureBarWidget { get; set; }

        public LabelWidget LevelLabelWidget { get; set; }

        public virtual bool ShowTouchWidget => m_componentPlayer.ComponentInput.IsControlledByTouch;

        public int CloseTime;

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        static readonly int[] s_drawOrders = [9];

        public int[] DrawOrders => s_drawOrders;

        public virtual void DisplayLargeMessage(string largeText, string smallText, float duration, float delay) {
            if (GameWidget != null) {
                m_message = new Message { LargeText = largeText, SmallText = smallText, Duration = duration, StartTime = Time.RealTime + delay };
            }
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
            if (skip || m_messageWidget == null) {
                return;
            }
            MessageWidget.Message message = new(text, color, blinking);
            DisplaySmallMessage(message, playNotificationSound);
        }

        // ReSharper disable MethodOverloadWithOptionalParameter
        public virtual void DisplaySmallMessage(string text, Color color, bool blinking, bool playNotificationSound, float fontScale = 1f) {
            // ReSharper restore MethodOverloadWithOptionalParameter
            if (m_messageWidget == null) {
                return;
            }
            MessageWidget.Message message = new(text, color, blinking, fontScale);
            DisplaySmallMessage(message, playNotificationSound);
        }

        /// <summary>
        ///     模组如果需要自定义类型的DisplaySmallMessage，比如彩虹渐变色的Message，可以自己建立对应的Message类型，并调用这个方法
        /// </summary>
        /// <param name="message"></param>
        /// <param name="playNotificationSound"></param>
        public virtual void DisplaySmallMessage(MessageWidget.Message message, bool playNotificationSound) {
            if (m_messageWidget == null) {
                return;
            }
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
            if (GameWidget == null) {
                return;
            }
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

        public override void Load(ValuesDictionary valuesDictionary) {
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemTimeOfDay = Project.FindSubsystem<SubsystemTimeOfDay>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemSky = Project.FindSubsystem<SubsystemSky>(true);
            m_subsystemWeather = Project.FindSubsystem<SubsystemWeather>(true);
            m_subsystemBlockBehaviors = Project.FindSubsystem<SubsystemBlockBehaviors>(true);
            m_componentPlayer = Entity.FindComponent<ComponentPlayer>(true);
            m_componentInput = Entity.FindComponent<ComponentInput>();
            m_keyboardHelpMessageShown = valuesDictionary.GetValue<bool>("KeyboardHelpMessageShown");
            m_gamepadHelpMessageShown = valuesDictionary.GetValue<bool>("GamepadHelpMessageShown");
            GameWidget = m_componentPlayer.GameWidget;
            if (GameWidget == null) {
                return;
            }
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
            WaterBarWidget = guiWidget.Children.Find<ValueBarWidget>("WaterBar");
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
            m_largeMessageLabel = m_largeMessageWidget.Children.Find<LabelWidget>("LargeLabel");
            m_smallMessageLabel = m_largeMessageWidget.Children.Find<LabelWidget>("SmallLabel");
            m_messageWidget = guiWidget.Children.Find<MessageWidget>("Message");
            WorldSettings worldSettings = m_subsystemGameInfo.WorldSettings;
            GameMode gameMode = worldSettings.Rules.GameMode;
            bool isCreative = gameMode == GameMode.Creative;
            m_creativeFlyButtonWidget.IsVisible = isCreative;
            m_timeOfDayButtonWidget.IsVisible = isCreative;
            m_lightningButtonWidget.IsVisible = isCreative;
            m_precipitationButtonWidget.IsVisible = isCreative && worldSettings.EnvironmentRules.AreWeatherEffectsEnabled;
            m_fogButtonWidget.IsVisible = isCreative && worldSettings.EnvironmentRules.AreWeatherEffectsEnabled;
            //启动冒险模式
            bool adventureEnabled = worldSettings.Rules.AreAdventureSurvivalMechanicsEnabled;
            HealthBarWidget.IsVisible = !isCreative;
            FoodBarWidget.IsVisible = !isCreative && adventureEnabled;
            WaterBarWidget.IsVisible = !isCreative && adventureEnabled;
            TemperatureBarWidget.IsVisible = !isCreative && adventureEnabled;
            LevelLabelWidget.IsVisible = !isCreative && adventureEnabled;
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            valuesDictionary.SetValue("KeyboardHelpMessageShown", m_keyboardHelpMessageShown);
            valuesDictionary.SetValue("GamepadHelpMessageShown", m_gamepadHelpMessageShown);
        }

        public override void OnEntityAdded() {
            ShortInventoryWidget?.AssignComponents(m_componentPlayer.ComponentMiner.Inventory);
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


