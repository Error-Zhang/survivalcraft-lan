using Engine;
using Engine.Input;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("Input")]
    public partial class ComponentInput : Component, IUpdateable, IFixedUpdateable {
        public static volatile float VrFadeAlpha;
        public static float VrSnapBodyRotation;
        public static float VrSnapCameraRotation;

        public SubsystemTime m_subsystemTime;

        public ComponentGui m_componentGui;

        public ComponentPlayer m_componentPlayer;

        public PlayerInput m_playerInput;

        double? m_lastJumpTime;

        private const double SprintDoubleTapTime = 0.3;
        private double? m_lastForwardTapTime;
        private bool m_sprintKeyHeld;
        private bool m_forwardKeyWasHeld;
        readonly FixedPlayerInputBuffer m_fixedInputBuffer = new();
        int? m_lastFixedInputFrame;

        public Vector2 m_vrSmoothLook;
        public bool m_vrSnapTurning;
        public float m_vrSnapFadeTimer;

        public SubsystemTerrain m_subsystemTerrain;
        public Vector3? m_vrTeleportTarget;
        public List<Vector3> m_vrTeleportArcPoints = new();
        public bool m_vrTeleportValid;
        public bool m_vrTeleportForceCrouch;
        public bool m_vrTeleportStickActive;
        public bool m_vrTeleportSuppressAfterBackward;
        public int m_vrTeleportHitFace;

        public bool ToggleFlyInDoubleJump { get; set; } = true;
        public PlayerInput PlayerInput => m_playerInput;

        public bool IsControlledByTouch { get; set; } = Touch.IsTouched;

        public bool IsControlledByVr => VrManager.IsFrameActive
            && (m_componentPlayer.GameWidget.Input.Devices & WidgetInputDevice.VrControllers) != WidgetInputDevice.None;

        public bool AllowHandleInput { get; set; } = true;

        /// <summary>
        ///     Blocks all gameplay input while an in-game UI such as chat owns the input.
        /// </summary>
        public bool GameplayInputBlocked { get; set; }

        public IInventory SplitSourceInventory { get; set; }

        public int SplitSourceSlotIndex { get; set; }

        public Vector2? SetMousePositionInNextFrame { get; set; }

        public UpdateOrder UpdateOrder => UpdateOrder.Input;

        public float FixedUpdateOrder => (float)UpdateOrder.Input;

        internal FixedPlayerInput FixedInput { get; private set; }

        public virtual void SetSplitSourceInventoryAndSlot(IInventory inventory, int slotIndex) {
            SplitSourceInventory = inventory;
            SplitSourceSlotIndex = slotIndex;
        }

        bool HasOpenDialogs => DialogsManager.HasDialogs(m_componentPlayer.GuiWidget);

        public virtual void Update(float dt) {
            m_playerInput = default;
            if (!m_componentPlayer.PlayerData.IsMainPlayer) {
                ResetSprintGesture();
                ResetJumpGesture();
                UpdateViewHold(null);
                ClearFixedInput();
                return;
            }
            WidgetInput input = m_componentPlayer.GameWidget.Input;
            if (GameplayInputBlocked) {
                ResetSprintGesture();
                ResetJumpGesture();
                UpdateViewHold(null);
                ClearFixedInput();
                input.IsMouseCursorVisible = true;
                return;
            }
            UpdateInputFromMouseAndKeyboard(input);
            UpdateInputFromGamepad(input);
            UpdateInputFromVrControllers(input);
            UpdateInputFromWidgets(input);
            m_playerInput.CameraMove = m_playerInput.Move;
            m_playerInput.CameraCrouchMove = m_playerInput.CrouchMove;
            m_playerInput.CameraLook = m_playerInput.Look;
            if (!Window.IsActive
                || !m_componentPlayer.PlayerData.IsReadyForPlaying) {
                m_playerInput = default;
            }
            else if (m_componentPlayer.ComponentHealth.Health <= 0f
                || m_componentPlayer.ComponentSleep.SleepFactor > 0f
                || !m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled) {
                m_playerInput = new PlayerInput {
                    CameraMove = m_playerInput.CameraMove,
                    CameraCrouchMove = m_playerInput.CameraCrouchMove,
                    CameraLook = m_playerInput.CameraLook,
                    TimeOfDay = m_playerInput.TimeOfDay,
                    Precipitation = m_playerInput.Precipitation,
                    Fog = m_playerInput.Fog,
                    TakeScreenshot = m_playerInput.TakeScreenshot,
                    KeyboardHelp = m_playerInput.KeyboardHelp
                };
            }
            else if (m_componentPlayer.GameWidget.ActiveCamera.UsesMovementControls) {
                m_playerInput.Move = Vector3.Zero;
                m_playerInput.CrouchMove = Vector3.Zero;
                m_playerInput.Look = Vector2.Zero;
                m_playerInput.Jump = false;
                m_playerInput.ToggleCrouch = false;
                m_playerInput.ToggleCreativeFly = false;
            }
            if (m_playerInput.Move.LengthSquared() > 1f) {
                m_playerInput.Move = Vector3.Normalize(m_playerInput.Move);
            }
            if (m_playerInput.CrouchMove.LengthSquared() > 1f) {
                m_playerInput.CrouchMove = Vector3.Normalize(m_playerInput.CrouchMove);
            }
            bool canUseGameplayInput = Window.IsActive && m_componentPlayer.PlayerData.IsReadyForPlaying && AllowHandleInput
                && m_componentPlayer.ComponentHealth.Health > 0f && m_componentPlayer.ComponentSleep.SleepFactor <= 0f
                && m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled
                && !m_componentPlayer.GameWidget.ActiveCamera.UsesMovementControls
                && m_componentGui.ModalPanelWidget == null && !HasOpenDialogs;
            if (!canUseGameplayInput) {
                UpdateViewHold(null);
            }
            double now = Time.RealTime;
            if (UpdateJumpGesture(m_playerInput.Jump, canUseGameplayInput, now)) {
                m_playerInput.ToggleCreativeFly = true;
            }
            if (canUseGameplayInput && m_componentPlayer.CanSprint) {
                bool forwardHeld = m_playerInput.Move.Z > 0f && input.IsKeyOrMouseDown("MoveFront");
                m_playerInput.Sprint = UpdateSprintGesture(forwardHeld, forwardHeld && input.IsKeyOrMouseDownOnce("MoveFront"), now);
            }
            else {
                ResetSprintGesture();
            }
            if (SplitSourceInventory != null
                && SplitSourceInventory.GetSlotCount(SplitSourceSlotIndex) == 0) {
                SetSplitSourceInventoryAndSlot(null, -1);
            }
            PublishFixedInput();
        }

        public void UpdateFixed(float dt) => FixedInput = m_fixedInputBuffer.Consume();

        void PublishFixedInput() {
            if (!Window.IsActive
                || !AllowHandleInput
                || !m_componentPlayer.PlayerData.IsReadyForPlaying
                || m_componentPlayer.ComponentHealth.Health <= 0f
                || m_componentPlayer.ComponentSleep.SleepFactor > 0f
                || m_subsystemTime.AreAllLivingPlayersSleeping
                || m_subsystemTime.GameTimeFactor <= 0f
                || !m_componentPlayer.GameWidget.ActiveCamera.IsEntityControlEnabled
                || m_componentPlayer.GameWidget.ActiveCamera.UsesMovementControls
                || m_componentGui.ModalPanelWidget != null
                || HasOpenDialogs) {
                ClearFixedInput();
                return;
            }
            if (m_lastFixedInputFrame != Time.FrameIndex) {
                m_lastFixedInputFrame = Time.FrameIndex;
                m_fixedInputBuffer.Publish(m_playerInput, Time.FrameDuration);
            }
        }

        void ClearFixedInput() {
            m_fixedInputBuffer.Clear();
            FixedInput = default;
        }

        internal bool UpdateJumpGesture(bool jumpPressed, bool gameplayInputAvailable, double now) {
            if (!gameplayInputAvailable || !ToggleFlyInDoubleJump) {
                ResetJumpGesture();
                return false;
            }
            if (!jumpPressed) {
                return false;
            }

            bool repeated = m_lastJumpTime is double previous && now >= previous && now - previous < 0.3;
            m_lastJumpTime = repeated ? null : now;
            return repeated;
        }

        void ResetJumpGesture() => m_lastJumpTime = null;

        internal bool UpdateSprintGesture(bool forwardHeld, bool forwardPressed, double now) {
            if (!forwardHeld) {
                m_sprintKeyHeld = false;
            }
            else if (forwardPressed && !m_forwardKeyWasHeld) {
                m_sprintKeyHeld = m_lastForwardTapTime.HasValue && now - m_lastForwardTapTime.Value <= SprintDoubleTapTime;
                m_lastForwardTapTime = m_sprintKeyHeld ? null : now;
            }
            m_forwardKeyWasHeld = forwardHeld;
            return m_sprintKeyHeld;
        }

        private void ResetSprintGesture() {
            m_forwardKeyWasHeld = false;
            m_lastForwardTapTime = null;
            m_sprintKeyHeld = false;
        }

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_componentGui = Entity.FindComponent<ComponentGui>(true);
            m_componentPlayer = Entity.FindComponent<ComponentPlayer>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
        }

        public static float ProcessInputValue(float value, float deadZone, float saturationZone) =>
            MathF.Sign(value) * Math.Clamp((MathF.Abs(value) - deadZone) / (saturationZone - deadZone), 0f, 1f);

    }
}
