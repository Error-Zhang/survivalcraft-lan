using Engine;

namespace Game {
    public partial class ComponentGui {
        public virtual void HandleInput() {
            if (!m_componentPlayer.PlayerData.IsMainPlayer) {
                return;
            }

            WidgetInput input = m_componentPlayer.GameWidget.Input;
            PlayerInput playerInput = m_componentPlayer.ComponentInput.PlayerInput;
            ComponentRider rider = m_componentPlayer.ComponentRider;
            bool hammerStunned = m_componentPlayer.ComponentLocomotion.HammerStunActive;
            HandleHelpInput(in playerInput);
            HandleInventoryInput(in playerInput);
            HandleMovementInput(in playerInput, rider, hammerStunned);
            HandleEditInput(in playerInput);
            HandleFlightInput(in playerInput, rider, hammerStunned);
            HandleCameraInput(in playerInput);
            HandleWeatherInput(in playerInput);
            HandleTimeInput(in playerInput);
            HandleBackInput(input);
        }

        void HandleHelpInput(in PlayerInput playerInput) {
            if (m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled) {
                if (!m_keyboardHelpMessageShown
                    && (m_componentPlayer.PlayerData.InputDevice & WidgetInputDevice.Keyboard) != 0
                    && Time.PeriodicEvent(7.0, 0.0)) {
                    m_keyboardHelpMessageShown = true;
                    DisplaySmallMessage(LanguageControl.Get(fName, 1), Color.White, true, true);
                }
                else if (!m_gamepadHelpMessageShown
                    && (m_componentPlayer.PlayerData.InputDevice & WidgetInputDevice.Gamepads) != 0
                    && Time.PeriodicEvent(7.0, 0.0)) {
                    m_gamepadHelpMessageShown = true;
                    DisplaySmallMessage(LanguageControl.Get(fName, 2), Color.White, true, true);
                }
            }
            if (playerInput.KeyboardHelp) {
                ScreensManager.SwitchScreen("KeyboardMapping");
            }
            if (playerInput.GamepadHelp) {
                ScreensManager.SwitchScreen("GamepadMapping");
            }
            if (m_helpButtonWidget.IsClicked) {
                ScreensManager.SwitchScreen("Help");
            }
        }

        void HandleInventoryInput(in PlayerInput playerInput) {
            if (playerInput.ToggleInventory
                || m_inventoryButtonWidget.IsClicked) {
                if (IsInventoryVisible()) {
                    ModalPanelWidget = null;
                }
                else {
                    ModalPanelWidget = m_componentPlayer.ComponentMiner.Inventory is ComponentCreativeInventory
                        ? new CreativeInventoryWidget(m_componentPlayer.Entity)
                        : new FullInventoryWidget(
                            m_componentPlayer.ComponentMiner.Inventory,
                            m_componentPlayer.Entity.FindComponent<ComponentCraftingTable>(true)
                        );
                }
            }
            if (playerInput.ToggleClothing
                || m_clothingButtonWidget.IsClicked) {
                if (IsClothingVisible()) {
                    ModalPanelWidget = null;
                }
                else {
                    ClothingWidget clothingWidget = new(m_componentPlayer);
                    ModsManager.HookAction(
                        "ClothingWidgetOpen",
                        modLoader => {
                            modLoader.ClothingWidgetOpen(this, clothingWidget);
                            return false;
                        }
                    );
                    ModalPanelWidget = clothingWidget;
                }
            }
        }

        void HandleMovementInput(in PlayerInput playerInput, ComponentRider componentRider, bool hammerStunned) {
            if (m_crouchButtonWidget.IsClicked
                || playerInput.ToggleCrouch) {
                if (m_componentPlayer.ComponentBody.TargetCrouchFactor == 0f) {
                    if (m_componentPlayer.ComponentBody.StandingOnValue.HasValue) {
                        m_componentPlayer.ComponentBody.TargetCrouchFactor = 1f;
                        DisplaySmallMessage(LanguageControl.Get(fName, 3), Color.White, false, false);
                    }
                }
                else {
                    m_componentPlayer.ComponentBody.TargetCrouchFactor = 0f;
                    DisplaySmallMessage(LanguageControl.Get(fName, 4), Color.White, false, false);
                }
            }
            if (componentRider != null
                && !hammerStunned && (m_mountButtonWidget.IsClicked || playerInput.ToggleMount)) {
                bool flag = componentRider.Mount != null;
                if (flag) {
                    componentRider.StartDismounting();
                }
                else {
                    ComponentMount componentMount = componentRider.FindNearestMount();
                    if (componentMount != null) {
                        componentRider.StartMounting(componentMount);
                    }
                }
                if (componentRider.Mount != null != flag) {
                    DisplaySmallMessage(
                        componentRider.Mount != null ? LanguageControl.Get(fName, 5) : LanguageControl.Get(fName, 6),
                        Color.White,
                        false,
                        false
                    );
                }
            }
        }

        void HandleEditInput(in PlayerInput playerInput) {
            if (!m_editItemButton.IsClicked && !playerInput.EditItem) {
                return;
            }

            if (m_componentPlayer.ComponentBlockHighlight.NearbyEditableCell is Point3 target) {
                TryEditHighlightedBlock(target);
                return;
            }

            if (!TryGetEditableInventorySlot(out IInventory inventory, out int slot, out int contents)) {
                return;
            }
            foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                if (behavior.OnEditInventoryItem(inventory, slot, m_componentPlayer)) {
                    break;
                }
            }
        }

        bool TryGetEditableInventorySlot(out IInventory inventory, out int slot, out int contents) {
            inventory = m_componentPlayer.ComponentMiner.Inventory;
            slot = inventory?.ActiveSlotIndex ?? -1;
            contents = BuiltInBlocks.Air;
            if (inventory == null || unchecked((uint)slot) >= (uint)inventory.SlotsCount) {
                return false;
            }

            long value = inventory.GetSlotValue(slot);
            contents = Terrain.ExtractContents(value);
            return m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[contents]?.IsEditable_(value) == true;
        }

        void HandleFlightInput(in PlayerInput playerInput, ComponentRider componentRider, bool hammerStunned) {
            if (m_creativeFlyButtonWidget.IsVisible
                && !hammerStunned && (m_creativeFlyButtonWidget.IsClicked || playerInput.ToggleCreativeFly)
                && componentRider?.Mount == null) {
                bool isCreativeFlyEnabled = m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled;
                m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled = !isCreativeFlyEnabled;
                if (m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled != isCreativeFlyEnabled) {
                    if (m_componentPlayer.ComponentLocomotion.IsCreativeFlyEnabled) {
                        m_componentPlayer.ComponentLocomotion.JumpOrder = 1f;
                        DisplaySmallMessage(LanguageControl.Get(fName, 7), Color.White, false, false);
                    }
                    else {
                        DisplaySmallMessage(LanguageControl.Get(fName, 8), Color.White, false, false);
                    }
                }
                ModsManager.HookAction("OnNetworkPlayerCreativeFly", loader => loader.OnNetworkPlayerCreativeFly(this, m_componentPlayer));
            }
        }

        void HandleCameraInput(in PlayerInput playerInput) {
            if (m_cameraButtonWidget.IsClicked
                || playerInput.SwitchCameraMode) {
                ModsManager.HookAction(
                    "OnCameraChange",
                    modLoader => {
                        modLoader.OnCameraChange(m_componentPlayer, this);
                        return false;
                    }
                );
            }
            if (m_photoButtonWidget.IsClicked
                || playerInput.TakeScreenshot) {
                ScreenCaptureManager.CapturePhoto(
                    delegate { DisplaySmallMessage(LanguageControl.Get(fName, 13), Color.White, false, false); },
                    delegate { DisplaySmallMessage(LanguageControl.Get(fName, 14), Color.White, false, false); }
                );
            }
        }

        void HandleWeatherInput(in PlayerInput playerInput) {
            if (m_lightningButtonWidget.IsVisible
                && (m_lightningButtonWidget.IsClicked || playerInput.Lighting)) {
                Matrix matrix = Matrix.CreateFromQuaternion(m_componentPlayer.ComponentCreatureModel.EyeRotation);
                if (!NetworkManager.IsClientRunning) {
                    m_subsystemWeather.ManualLightingStrike(m_componentPlayer.ComponentCreatureModel.EyePosition, matrix.Forward);
                }
                else ModsManager.HookAction("OnNetworkManualLightingStrike", loader => loader.OnNetworkManualLightingStrike(this, m_componentPlayer.ComponentCreatureModel.EyePosition, matrix.Forward));
            }
            if (m_precipitationButtonWidget.IsVisible
                && (m_precipitationButtonWidget.IsClicked || playerInput.Precipitation)) {
                int weatherType;
                if (m_subsystemWeather.IsPrecipitationStarted) {
                    m_subsystemWeather.ManualPrecipitationEnd();
                    DisplaySmallMessage(LanguageControl.Get(fName, 20), Color.White, false, false);
                    weatherType = 1;
                }
                else {
                    m_subsystemWeather.ManualPrecipitationStart();
                    DisplaySmallMessage(LanguageControl.Get(fName, 21), Color.White, false, false);
                    weatherType = 2;
                }
                ModsManager.HookAction(nameof(ModLoader.OnNetworkManualWeatherChange), loader => loader.OnNetworkManualWeatherChange(this, weatherType));
            }
            if (m_fogButtonWidget.IsVisible
                && (m_fogButtonWidget.IsClicked || playerInput.Fog)) {
                int weatherType;
                if (m_subsystemWeather.IsFogStarted) {
                    m_subsystemWeather.ManualFogEnd();
                    DisplaySmallMessage(LanguageControl.Get(fName, 22), Color.White, false, false);
                    weatherType = 3;
                }
                else {
                    m_subsystemWeather.ManualFogStart();
                    DisplaySmallMessage(LanguageControl.Get(fName, 23), Color.White, false, false);
                    weatherType = 4;
                }
                ModsManager.HookAction(nameof(ModLoader.OnNetworkManualWeatherChange), loader => loader.OnNetworkManualWeatherChange(this, weatherType));
            }
        }

        void HandleTimeInput(in PlayerInput playerInput) {
            if (m_timeOfDayButtonWidget.IsVisible
                && (m_timeOfDayButtonWidget.IsClicked || playerInput.TimeOfDay)) {
                float num2 = UnitCycle.ForwardDistance(m_subsystemTimeOfDay.TimeOfDay, m_subsystemTimeOfDay.Middawn);
                float num3 = UnitCycle.ForwardDistance(m_subsystemTimeOfDay.TimeOfDay, m_subsystemTimeOfDay.Midday);
                float num4 = UnitCycle.ForwardDistance(m_subsystemTimeOfDay.TimeOfDay, m_subsystemTimeOfDay.Middusk);
                float num5 = UnitCycle.ForwardDistance(m_subsystemTimeOfDay.TimeOfDay, m_subsystemTimeOfDay.Midnight);
                float num6 = MathUtils.Min(num2, num3, num4, num5);
                byte? type1 = null;
                if (num2 == num6) {
                    m_subsystemTimeOfDay.TimeOfDayOffset += num2;
                    DisplaySmallMessage(LanguageControl.Get(fName, 15), Color.White, false, false);
                    type1 = 0;
                }
                else if (num3 == num6) {
                    m_subsystemTimeOfDay.TimeOfDayOffset += num3;
                    DisplaySmallMessage(LanguageControl.Get(fName, 16), Color.White, false, false);
                    type1 = 1;
                }
                else if (num4 == num6) {
                    m_subsystemTimeOfDay.TimeOfDayOffset += num4;
                    DisplaySmallMessage(LanguageControl.Get(fName, 17), Color.White, false, false);
                    type1 = 2;
                }
                else if (num5 == num6) {
                    m_subsystemTimeOfDay.TimeOfDayOffset += num5;
                    DisplaySmallMessage(LanguageControl.Get(fName, 18), Color.White, false, false);
                    type1 = 3;
                }
                if (type1.HasValue) {
                    ModsManager.HookAction("OnNetworkManualTimeChange", loader => loader.OnNetworkManualTimeChange(this, m_subsystemTimeOfDay.m_subsystemGameInfo.TotalElapsedGameTime, m_subsystemTimeOfDay.TimeOfDayOffset));
                }
            }
        }

        void HandleBackInput(WidgetInput input) {
            if (ModalPanelWidget != null) {
                if (input.Cancel
                    || input.Back
                    || m_backButtonWidget.IsClicked) {
                    ModalPanelWidget = null;
                }
            }
            else if (input.Back
                || m_backButtonWidget.IsClicked) {
                DialogsManager.ShowDialog(m_componentPlayer.GuiWidget, new GameMenuDialog(m_componentPlayer));
            }
        }

        internal bool TryEditHighlightedBlock(Point3 target) {
            TerrainUpdater updater = m_subsystemTerrain.TerrainUpdater;
            if (!m_subsystemTerrain.Terrain.IsCellValid(target) || !updater.TryGetResidentCell(target, out long value)) {
                return false;
            }
            int contents = Terrain.ExtractContents(value);
            if (m_subsystemTerrain.RuntimeServices.BlockRegistry.Blocks[contents]?.IsEditable_(value) != true) {
                return false;
            }
            foreach (SubsystemBlockBehavior behavior in m_subsystemBlockBehaviors.GetBlockBehaviors(contents)) {
                if (behavior.OnEditBlock(target.X, target.Y, target.Z, value, m_componentPlayer)) {
                    return true;
                }
            }
            return false;
        }
    }
}
