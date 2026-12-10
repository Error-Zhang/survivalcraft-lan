using Engine;

using GameEntitySystem;
using Game.Gameplay;
using System;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("Player")]
    public class ComponentPlayer : ComponentCreature, IUpdateable {

        public SubsystemGameInfo m_subsystemGameInfo;

        public SubsystemTime m_subsystemTime;

        public SubsystemAudio m_subsystemAudio;

        public SubsystemPickables m_subsystemPickables;

        public SubsystemTerrain m_subsystemTerrain;

        public bool m_aimHintIssued;

        public static string fName = "ComponentPlayer";

        public double m_lastActionTime;

        double m_lastInteractionTime;

        public bool m_speedOrderBlocked;

        public Ray3? m_aim;

        public bool m_isAimBlocked;

        public bool m_isDigBlocked;

        public bool m_doAimBlockLook = true; //手机端在执行Aim操作的时候，允许旋转屏幕，比如RYSH的喝水、武器的格挡

        public bool m_allowAddLookOrder = true;

        public double? m_aimStartTime;

        public double AimDuration {
            get {
                if (m_aimStartTime.HasValue) {
                    return m_subsystemTime.GameTime - m_aimStartTime.Value;
                }
                return -1;
            }
        }

        public PlayerData PlayerData { get; set; }

        private bool m_sprintRequested;
        private double m_networkSprintUntil;

        internal bool CanSprint =>
            ComponentHealth.Health > 0f
            && ComponentSleep.SleepFactor <= 0f
            && ComponentRider.Mount == null
            && ComponentBody.ParentBody == null
            && !ComponentBody.IsCrouching
            && ComponentBody.TargetCrouchFactor <= 0f
            && ComponentBody.ImmersionFactor <= 0.2f
            && !ComponentLocomotion.LadderValue.HasValue
            && !ComponentLocomotion.IsCreativeFlyEnabled
            && !Game.ComponentLocomotion.IsCreativeFlyEnabledSet
            && ComponentLocomotion.StunTime <= 0f
            && !ComponentLocomotion.DisableInputMovement
            && (ComponentVitalStats.Food > 0f
                || m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative
                || !m_subsystemGameInfo.WorldSettings.Rules.AreAdventureSurvivalMechanicsEnabled);

        public bool IsSprinting =>
            (PlayerData.IsMainPlayer ? m_sprintRequested : NetworkManager.IsServerRunning && Time.RealTime < m_networkSprintUntil)
            && CanSprint;

        public void SetNetworkSprint(bool sprinting) {
            m_networkSprintUntil = sprinting ? Time.RealTime + 1.0 : 0.0;
        }

        public enum InteractEvent {
            None,
            Start
        }

        /// <summary>
        /// The resolved branch of an interaction request. Place is deliberately
        /// kept as a child result of Interact rather than a root input channel.
        /// </summary>
        public enum InteractAction : byte {
            None,
            Use,
            Interact,
            Place
        }

        public enum AimEvent {
            None,
            InProgress,
            Cancel,
            Complete
        }

        public enum DigEvent {
            None,
            Start,
            Cancel,
            End
        }

        public interface INetworkAction { }

        public struct DigEventItem : INetworkAction {
            public DigEvent digEvent;
            public Ray3? NetDigRay;
            public TerrainRaycastResult? NetDigRaycast;
            public bool HasDigTarget;
            public CellFace DigTarget;
            public long DigOldValue;
            public long DigExpectedValue;
        }

        public struct AimEventItem : INetworkAction {
            public AimEvent aimEvent;
            public Ray3? NetAim;
        }

        public readonly record struct HitEventItem(int BodyId, Vector3 HitPosition, Vector3 HitDirection) : INetworkAction;

        public readonly record struct EatRequest(int Slot, long Food, Vector3 Direction, Action<IInventory> OnAccepted) : INetworkAction;

        public readonly record struct HammerRequest(
            HammerChargeAction Action,
            Vector3 Direction,
            float Charge,
            Action<float> OnAccepted
        ) : INetworkAction;

        public readonly record struct SelectSlotRequest(IInventory Inventory, int Slot) : INetworkAction;

        public readonly record struct PickBlockRequest(Vector3 Direction, int Slot, Action<IInventory> OnAccepted) : INetworkAction;

        public readonly record struct DropRequest : INetworkAction;

        public struct InteractEventItem : INetworkAction {
            public InteractEvent interactEvent;
            public InteractAction action;
            public Ray3 NetInteractRay;
            public TerrainRaycastResult? NetPlaceRaycast;
            public bool HasPlacePrediction;
            public int PlaceActionId;
            public CellFace PlaceCellFace;
            public long PlaceOldValue;
            public long PlaceExpectedValue;
        }

        public InteractEventItem interactEvent;
        public AimEventItem aimEvent;
        public DigEventItem digEvent;

        public InteractEventItem last_interactEvent;
        public AimEventItem last_aimEvent;
        public DigEventItem last_digEvent;

        ReplicatedPlayerActions m_replicatedActions;
        public byte LastActiveSlot;

        public void EnqueueNetworkAction(INetworkAction request) =>
            (m_replicatedActions ??= new ReplicatedPlayerActions(this)).Enqueue(request);

        public GameWidget GameWidget => PlayerData.GameWidget;

        public ContainerWidget GuiWidget => GameWidget?.GuiWidget;

        public ViewWidget ViewWidget => GameWidget?.ViewWidget;

        public ComponentGui ComponentGui { get; set; }

        public ComponentInput ComponentInput { get; set; }

        public ComponentBlockHighlight ComponentBlockHighlight { get; set; }

        public ComponentScreenOverlays ComponentScreenOverlays { get; set; }

        public ComponentAimingSights ComponentAimingSights { get; set; }

        public ComponentMiner ComponentMiner { get; set; }

        private ComponentPlayerEating m_eating;
        private ComponentPlayerHammerAttack m_hammerAttack;

        internal float HammerPose => m_hammerAttack?.Pose ?? 0f;

        internal float HammerSwingViewPitch => m_hammerAttack?.SwingViewPitch ?? 0f;

        internal void InterruptHammerChargeOnDamage(float damage) => m_hammerAttack?.InterruptOnDamage(damage);

        internal bool ApplyNetworkHammerCharge(HammerChargeAction action, Vector3 direction, ref float charge, bool authoritative) =>
            m_hammerAttack != null && m_hammerAttack.ApplyNetworkCharge(action, direction, ref charge, authoritative);

        internal bool TryEatNetworkFood(int slot, long value, Vector3 direction) => m_eating?.TryEatNetworkFood(slot, value, direction) == true;

        internal void ShowNetworkEating(long value) => m_eating?.ShowNetworkEating(value);

        public ComponentRider ComponentRider { get; set; }

        public ComponentSleep ComponentSleep { get; set; }

        public ComponentVitalStats ComponentVitalStats { get; set; }

        public ComponentSickness ComponentSickness { get; set; }

        public ComponentFlu ComponentFlu { get; set; }

        public ComponentLevel ComponentLevel { get; set; }

        public ComponentClothing ComponentClothing { get; set; }

        public ComponentOuterClothingModel ComponentOuterClothingModel {
            // ReSharper disable UnusedAutoPropertyAccessor.Global
            get;
            // ReSharper restore UnusedAutoPropertyAccessor.Global
            set;
        }

        public void DoDrop() {
            if (ComponentMiner?.Inventory == null) {
                return;
            }
            IInventory inventory = ComponentMiner.Inventory;
            Vector3 position = ComponentBody.Position
                + new Vector3(0f, ComponentBody.StanceBoxSize.Y * 0.66f, 0f)
                + 0.25f * ComponentBody.Matrix.Forward;
            Vector3 velocity = 8f * Matrix.CreateFromQuaternion(ComponentCreatureModel.EyeRotation).Forward;
            DropInventoryItems(inventory, inventory.ActiveSlotIndex, inventory.GetSlotCount(inventory.ActiveSlotIndex), position, velocity);
        }

        /// <summary>
        /// 统一的丢弃路径：Q 键丢弃（DoDrop）与拖拽丢弃（ViewWidget.DragDrop）都走这里。
        /// </summary>
        /// <returns>实际从库存移除的数量。</returns>
        public int DropInventoryItems(IInventory inventory, int slotIndex, int count, Vector3 position, Vector3 velocity) {
            if (inventory == null) {
                return 0;
            }
            long slotValue = inventory.GetSlotValue(slotIndex);
            int removeCount = MathUtils.Min(inventory.GetSlotCount(slotIndex), count);
            int num = inventory.RemoveSlotItems(slotIndex, removeCount);
            if (slotValue != 0 && num > 0) {
                if (NetworkManager.IsServerRunning) {
                    Pickable pickable = m_subsystemPickables.CreatePickable(slotValue, num, position, velocity, null, Entity);
                    if (pickable != null) {
                        Pickable registered = m_subsystemPickables.AddPickable(pickable);
                        if (registered != null) {
                            NetworkManager.QueuePickableCreate(registered);
                        }
                    }
                }
                else {
                    m_subsystemPickables.AddPickable(slotValue, num, position, velocity, null, Entity);
                }
                ModsManager.HookAction("OnPlayerDroppedItems", loader => loader.OnPlayerDroppedItems(this, inventory, slotIndex, num));
            }
            return num;
        }

        public UpdateOrder UpdateOrder => UpdateOrder.Default;

        public DragHostWidget m_dragHostWidget;

        public DragHostWidget DragHostWidget {
            get {
                if (m_dragHostWidget == null) {
                    m_dragHostWidget = GameWidget?.FindChild<DragHostWidget>(false);
                }
                return m_dragHostWidget;
            }
        }

        public virtual void DealWithPlayerInteract(int priorityUse,
            int priorityPlace,
            int priorityInteract,
            PlayerInput playerInput,
            TerrainRaycastResult? terrainRaycastResult,
            MovingBlocksRaycastResult? movingBlocksRaycastResult,
            out bool flag,
            out InteractAction action) {
            action = PlayerBlockInteraction.Execute(ComponentMiner, priorityUse, priorityPlace, priorityInteract, playerInput.Interact,
                terrainRaycastResult, movingBlocksRaycastResult);
            flag = action != InteractAction.None;
            if (flag) {
                m_subsystemTerrain.TerrainUpdater.RequestSynchronousUpdate();
                m_isAimBlocked = true;
            }
        }

        internal bool CanInteractNow(double interval) => m_subsystemTime.GameTime - m_lastInteractionTime > interval;

        internal bool ExecutePlayerInteraction(int usePriority, int placePriority, int interactionPriority, PlayerInput input,
            TerrainRaycastResult? terrainHit, MovingBlocksRaycastResult? movingHit, out InteractAction action) {
            DealWithPlayerInteract(usePriority, placePriority, interactionPriority, input, terrainHit, movingHit, out bool handled, out action);
            if (handled) {
                m_lastInteractionTime = m_subsystemTime.GameTime;
            }
            return handled;
        }

        static bool IsAimRayChanged(Ray3? previous, Ray3? current) {
            if (!previous.HasValue || !current.HasValue) {
                return previous.HasValue != current.HasValue;
            }

            Vector3 previousDirection = previous.Value.Direction;
            Vector3 currentDirection = current.Value.Direction;
            if (previousDirection.LengthSquared() > 1E-06f) {
                previousDirection = Vector3.Normalize(previousDirection);
            }
            if (currentDirection.LengthSquared() > 1E-06f) {
                currentDirection = Vector3.Normalize(currentDirection);
            }

            // Avoid emitting an Aim packet for every frame of an unchanged
            // mouse/touch ray, while still keeping continuous aiming responsive.
            return Vector3.DistanceSquared(previous.Value.Position, current.Value.Position) > 0.0025f
                || Vector3.Dot(previousDirection, currentDirection) < 0.9995f;
        }

        public virtual void Update(float dt) {
            if (PlayerData.IsMainPlayer && ComponentMiner?.Inventory != null && LastActiveSlot != ComponentMiner.Inventory.ActiveSlotIndex) {
                LastActiveSlot = (byte)ComponentMiner.Inventory.ActiveSlotIndex;
                ModsManager.HookAction("OnNetworkActiveSlotChanged", loader => loader.OnNetworkActiveSlotChanged(this));
            }
            PlayerInput playerInput = ComponentInput.PlayerInput;
            bool hammerStunned = ComponentLocomotion.HammerStunActive;
            if (hammerStunned) {
                playerInput.Move = playerInput.CrouchMove = Vector3.Zero;
                playerInput.VrMove = null;
                playerInput.VrLook = null;
                playerInput.Look = Vector2.Zero;
                playerInput.Jump = playerInput.Sprint = playerInput.Drop = playerInput.IsAttackHeld = false;
                playerInput.ScrollInventory = 0;
                playerInput.SelectInventorySlot = null;
                playerInput.PickBlockType = null;
                playerInput.Hit = playerInput.Dig = playerInput.Aim = playerInput.Interact = playerInput.HeldAttackViewRay = null;
            }
            m_sprintRequested = false;
            if (ComponentInput.IsControlledByTouch
                && m_aim.HasValue
                && m_doAimBlockLook) {
                playerInput.Look = Vector2.Zero;
            }
            if (ComponentMiner.Inventory != null && ComponentGui.ShortInventoryWidget is { } shortInventory) {
                int max = shortInventory.m_inventory is ComponentCreativeInventory
                    ? shortInventory.MaxVisibleSlotsCountInCreative
                    : shortInventory.MaxVisibleSlotsCount;
                ComponentMiner.Inventory.ActiveSlotIndex = SettingsManager.ShortInventoryLooping
                    ? (ComponentMiner.Inventory.ActiveSlotIndex + playerInput.ScrollInventory + max) % max//加上max再取模，防止出现负数结果
                    : ComponentMiner.Inventory.ActiveSlotIndex + playerInput.ScrollInventory;
                if (playerInput.SelectInventorySlot.HasValue) {
                    ComponentMiner.Inventory.ActiveSlotIndex = Math.Clamp(playerInput.SelectInventorySlot.Value, 0, max - 1);
                }
            }
            m_hammerAttack?.UpdateInput(ref playerInput);
            ComponentMount mount = ComponentRider.Mount;
            if (mount != null) {
                ComponentSteedBehavior componentSteedBehavior = mount.Entity.FindComponent<ComponentSteedBehavior>();
                ComponentBoat componentBoat = mount.Entity.FindComponent<ComponentBoat>();
                if (componentSteedBehavior != null) {
                    bool skipVanilla_h = false;
                    ModsManager.HookAction(
                        "OnPlayerControlSteed",
                        loader => {
                            loader.OnPlayerControlSteed(this, skipVanilla_h, out bool skipVanilla);
                            skipVanilla_h |= skipVanilla;
                            return false;
                        }
                    );
                    if (!skipVanilla_h) {
                        if (playerInput.Move.Z > 0.5f
                            && !m_speedOrderBlocked) {
                            m_subsystemAudio.PlayRandomSound(
                                PlayerData.PlayerClass == PlayerClass.Male ? "Audio/Creatures/MaleYellFast" : "Audio/Creatures/FemaleYellFast",
                                0.75f,
                                0f,
                                ComponentBody.Position,
                                2f,
                                false
                            );
                            componentSteedBehavior.SpeedOrder = 1;
                            m_speedOrderBlocked = true;
                        }
                        else if (playerInput.Move.Z < -0.5f
                            && !m_speedOrderBlocked) {
                            m_subsystemAudio.PlayRandomSound(
                                PlayerData.PlayerClass == PlayerClass.Male ? "Audio/Creatures/MaleYellSlow" : "Audio/Creatures/FemaleYellSlow",
                                0.75f,
                                0f,
                                ComponentBody.Position,
                                2f,
                                false
                            );
                            componentSteedBehavior.SpeedOrder = -1;
                            m_speedOrderBlocked = true;
                        }
                        else if (MathF.Abs(playerInput.Move.Z) <= 0.25f) {
                            m_speedOrderBlocked = false;
                        }
                        componentSteedBehavior.TurnOrder = playerInput.Move.X;
                        componentSteedBehavior.JumpOrder = playerInput.Jump ? 1 : 0;
                        ComponentLocomotion.LookOrder = new Vector2(playerInput.Look.X, 0f);
                    }
                }
                else if (componentBoat != null) {
                    bool skipVanilla_h = false;
                    ModsManager.HookAction(
                        "OnPlayerControlBoat",
                        loader => {
                            loader.OnPlayerControlBoat(this, skipVanilla_h, out bool skipVanilla);
                            skipVanilla_h |= skipVanilla;
                            return false;
                        }
                    );
                    if (!skipVanilla_h) {
                        componentBoat.TurnOrder = playerInput.Move.X;
                        componentBoat.MoveOrder = playerInput.Move.Z;
                        ComponentLocomotion.LookOrder = new Vector2(playerInput.Look.X, 0f);
                        ComponentCreatureModel.RowLeftOrder = playerInput.Move.X < -0.2f || playerInput.Move.Z > 0.2f;
                        ComponentCreatureModel.RowRightOrder = playerInput.Move.X > 0.2f || playerInput.Move.Z > 0.2f;
                    }
                }
                else {
                    bool skipVanilla_h = false;
                    ModsManager.HookAction(
                        "OnPlayerControlOtherMount",
                        loader => {
                            loader.OnPlayerControlOtherMount(this, skipVanilla_h, out bool skipVanilla);
                            skipVanilla_h |= skipVanilla;
                            return false;
                        }
                    );
                }
            }
            else {
                bool skipVanilla_h = false;
                ModsManager.HookAction(
                    "OnPlayerControlWalk",
                    loader => {
                        loader.OnPlayerControlWalk(this, skipVanilla_h, out bool skipVanilla);
                        skipVanilla_h |= skipVanilla;
                        return false;
                    }
                );
                if (!skipVanilla_h) {
                    ComponentLocomotion.WalkOrder = ComponentBody.IsCrouching
                        ? 0.66f * new Vector2(playerInput.CrouchMove.X, playerInput.CrouchMove.Z)
                        : new Vector2(playerInput.Move.X, playerInput.Move.Z);
                    m_sprintRequested = playerInput.Sprint && playerInput.Move.Z > 0f;
                    ComponentLocomotion.FlyOrder = new Vector3(0f, playerInput.Move.Y, 0f);
                    ComponentLocomotion.TurnOrder = playerInput.Look * new Vector2(1f, 0f);
                    ComponentLocomotion.JumpOrder = MathUtils.Max(playerInput.Jump ? 1 : 0, ComponentLocomotion.JumpOrder);
                }
            }
            if (m_allowAddLookOrder) {
                ComponentLocomotion.LookOrder += playerInput.Look * (SettingsManager.FlipVerticalAxis ? new Vector2(0f, -1f) : new Vector2(0f, 1f));
                ComponentLocomotion.VrLookOrder = playerInput.VrLook;
                ComponentLocomotion.VrMoveOrder = playerInput.VrMove;
            }
            ModsManager.HookAction("OnNetworkPlayerBodyUpdate", loader => loader.OnNetworkPlayerBodyUpdate(this, PlayerData.IsMainPlayer));

            m_replicatedActions?.Update(hammerStunned);

            int contents = Terrain.ExtractContents(ComponentMiner.ActiveBlockValue);
            Block block = ComponentMiner.RuntimeServices.BlockRegistry.Blocks[contents];
            bool shouldSyncPlayerEvents = PlayerData.IsMainPlayer;
            if (shouldSyncPlayerEvents) {
                digEvent = default;
                interactEvent = default;
                aimEvent = default;
            }

            bool flag = false;
            if (playerInput.Interact.HasValue) {
                double timeIntervalLastActionTime = 0.33;
                var (priorityUse, priorityPlace, priorityInteract, terrainRaycastResult, movingBlocksRaycastResult) =
                    PlayerBlockInteraction.Detect(ComponentMiner, block, playerInput.Interact.Value);
                ModsManager.HookAction(
                    "OnPlayerInputInteract",
                    loader => {
                        // ReSharper disable AccessToModifiedClosure
                        loader.OnPlayerInputInteract(
                            this,
                            ref flag,
                            ref timeIntervalLastActionTime,
                            ref priorityUse,
                            ref priorityInteract,
                            ref priorityPlace
                        );
                        // ReSharper restore AccessToModifiedClosure
                        return false;
                    }
                );
                if (!flag && CanInteractNow(timeIntervalLastActionTime)) {
                    if (shouldSyncPlayerEvents) {
                        interactEvent.interactEvent = InteractEvent.Start;
                        interactEvent.NetInteractRay = playerInput.Interact.Value;
                        interactEvent.NetPlaceRaycast = terrainRaycastResult;
                    }
                    flag = ExecutePlayerInteraction(
                        priorityUse,
                        priorityPlace,
                        priorityInteract,
                        playerInput,
                        terrainRaycastResult,
                        movingBlocksRaycastResult,
                        out InteractAction action
                    );
                    if (shouldSyncPlayerEvents) {
                        interactEvent.action = action;
                    }
                }
            }
            if (shouldSyncPlayerEvents && m_eating?.UpdateInput(playerInput, dt, flag) == true) {
                flag = true;
                playerInput.Aim = null;
            }
            float timeIntervalAim = m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative ? 0.1f : 1.4f;
            if (playerInput.Aim.HasValue) {
                bool skipVanilla_h = false;
                ModsManager.HookAction(
                    "UpdatePlayerInputAim",
                    loader => {
                        loader.UpdatePlayerInputAim(this, true, ref flag, ref timeIntervalAim, skipVanilla_h, out bool skip);
                        skipVanilla_h |= skip;
                        return false;
                    }
                );
                if (!skipVanilla_h
                    && block.IsAimable_(ComponentMiner.ActiveBlockValue)
                    && m_subsystemTime.GameTime - m_lastActionTime > timeIntervalAim) {
                    if (!m_isAimBlocked) {
                        Ray3 value = playerInput.Aim.Value;
                        Vector3 vector = GameWidget.ActiveCamera.WorldToScreen(value.Position + value.Direction, Matrix.Identity);
                        Point2 size = Window.Size;
                        if (vector.X >= size.X * 0.02f
                            && vector.X < size.X * 0.98f
                            && vector.Y >= size.Y * 0.02f
                            && vector.Y < size.Y * 0.98f) {
                            m_aim = value;
                            if (shouldSyncPlayerEvents) {
                                aimEvent.aimEvent = AimEvent.InProgress;
                                aimEvent.NetAim = value;
                            }
                            m_aimStartTime ??= m_subsystemTime.GameTime;
                            if (ComponentMiner.Aim(value, AimState.InProgress)) {
                                if (shouldSyncPlayerEvents) {
                                    aimEvent.aimEvent = AimEvent.Cancel;
                                }
                                ComponentMiner.Aim(m_aim.Value, AimState.Cancelled);
                                m_aim = null;
                                m_aimStartTime = null;
                                m_isAimBlocked = true;
                            }
                            else if (!m_aimHintIssued
                                && Time.PeriodicEvent(1.0, 0.0)) {
                                GameRuntimeServices.QueueEntityRealTimeExecution(
                                    Entity,
                                    Time.RealTime + 3.0,
                                    delegate {
                                        if (!m_aimHintIssued
                                            && m_aim.HasValue
                                            && !ComponentBody.IsCrouching) {
                                            m_aimHintIssued = true;
                                            ComponentGui.DisplaySmallMessage(LanguageControl.Get(fName, 1), Color.White, true, true);
                                        }
                                    }
                                );
                            }
                        }
                        else if (m_aim.HasValue) {
                            if (shouldSyncPlayerEvents) {
                                aimEvent.NetAim = m_aim;
                                aimEvent.aimEvent = AimEvent.Cancel;
                            }
                            ComponentMiner.Aim(m_aim.Value, AimState.Cancelled);
                            m_aim = null;
                            m_aimStartTime = null;
                            m_isAimBlocked = true;
                        }
                    }
                }
            }
            else {
                m_isAimBlocked = false;
                bool skipVanilla_h = false;
                ModsManager.HookAction(
                    "UpdatePlayerInputAim",
                    loader => {
                        loader.UpdatePlayerInputAim(this, false, ref flag, ref timeIntervalAim, skipVanilla_h, out bool skip);
                        skipVanilla_h |= skip;
                        return false;
                    }
                );
                if (!skipVanilla_h
                    && m_aim.HasValue) {
                    if (shouldSyncPlayerEvents) {
                        aimEvent.NetAim = m_aim;
                        aimEvent.aimEvent = hammerStunned ? AimEvent.Cancel : AimEvent.Complete;
                    }
                    ComponentMiner.Aim(m_aim.Value, hammerStunned ? AimState.Cancelled : AimState.Completed);
                    m_aim = null;
                    m_aimStartTime = null;
                    m_lastActionTime = m_subsystemTime.GameTime;
                }
            }
            flag |= m_aim.HasValue;
            if (playerInput.Hit.HasValue) {
                bool skipVanilla_ = false;
                double timeIntervalHit = 0.33;
                float meleeAttackRange = 2f;
                ModsManager.HookAction(
                    "OnPlayerInputHit",
                    loader => {
                        loader.OnPlayerInputHit(this, ref flag, ref timeIntervalHit, ref meleeAttackRange, skipVanilla_, out bool skip);
                        skipVanilla_ |= skip;
                        return false;
                    }
                );
                if (!skipVanilla_
                    && !flag
                    && m_subsystemTime.GameTime - m_lastActionTime > timeIntervalHit
                    && block.GetMeleeHitProbability(ComponentMiner.ActiveBlockValue) > 0
                    && meleeAttackRange > 0) {
                    BodyRaycastResult? bodyRaycastResult = ComponentMiner.Raycast<BodyRaycastResult>(
                        playerInput.Hit.Value,
                        RaycastMode.Interaction,
                        reach: meleeAttackRange
                    );
                    if (bodyRaycastResult.HasValue) {
                        flag = true;
                        m_isDigBlocked = true;
                        if (Vector3.Distance(bodyRaycastResult.Value.HitPoint(), ComponentCreatureModel.EyePosition) <= meleeAttackRange) {
                            if (NetworkManager.IsClientRunning) {
                                ComponentMiner.Poke(false);
                            }
                            else {
                                ComponentMiner.Hit(
                                    bodyRaycastResult.Value.ComponentBody,
                                    bodyRaycastResult.Value.HitPoint(),
                                    playerInput.Hit.Value.Direction
                                );
                            }
                            ModsManager.HookAction("OnNetworkPlayerHit", loader => loader.OnNetworkPlayerHit(this, bodyRaycastResult.Value.ComponentBody, bodyRaycastResult.Value.HitPoint(), playerInput.Hit.Value.Direction));
                        }
                    }
                }
            }
            double timeIntervalDig = 0.33;
            if (m_subsystemGameInfo.WorldSettings.Rules.GameMode == GameMode.Creative) {
                timeIntervalDig = ComponentMiner.RuntimeServices.SimulationSettings.CreativeDigTime;
            }
            if (playerInput.Dig.HasValue) {
                bool skipVanilla_ = false;
                ModsManager.HookAction(
                    "UpdatePlayerInputDig",
                    loader => {
                        loader.UpdatePlayerInputDig(this, true, ref flag, ref timeIntervalDig, skipVanilla_, out bool skip);
                        skipVanilla_ |= skip;
                        return false;
                    }
                );
                if (!skipVanilla_
                    && !flag
                    && !m_isDigBlocked
                    && m_subsystemTime.GameTime - m_lastActionTime > timeIntervalDig) {
                    TerrainRaycastResult? terrainRaycastResult2 = ComponentMiner.Raycast<TerrainRaycastResult>(
                        playerInput.Dig.Value,
                        RaycastMode.Digging
                    );
                    if (shouldSyncPlayerEvents) {
                        digEvent.digEvent = DigEvent.Start;
                        digEvent.NetDigRay = playerInput.Dig;
                        digEvent.NetDigRaycast = terrainRaycastResult2;
                        digEvent.HasDigTarget = false;
                        if (terrainRaycastResult2.HasValue
                            && ComponentMiner.TryGetDigOperation(
                                terrainRaycastResult2.Value,
                                out BlockPlacementData digValue,
                                out long oldValue
                            )) {
                            digEvent.HasDigTarget = true;
                            digEvent.DigTarget = digValue.CellFace;
                            digEvent.DigOldValue = oldValue;
                            digEvent.DigExpectedValue = digValue.Value;
                        }
                    }
                    if (terrainRaycastResult2.HasValue
                        && ComponentMiner.Dig(terrainRaycastResult2.Value)) {
                        if (shouldSyncPlayerEvents) {
                            digEvent.digEvent = DigEvent.End;
                        }
                        m_lastActionTime = m_subsystemTime.GameTime;
                        m_subsystemTerrain.TerrainUpdater.RequestSynchronousUpdate();
                    }
                }
            }
            if (!playerInput.Dig.HasValue) {
                m_isDigBlocked = false;
                bool skipVanilla_ = false;
                ModsManager.HookAction(
                    "UpdatePlayerInputDig",
                    loader => {
                        loader.UpdatePlayerInputDig(this, false, ref flag, ref timeIntervalDig, skipVanilla_, out bool skip);
                        skipVanilla_ |= skip;
                        return false;
                    }
                );
            }
            if (shouldSyncPlayerEvents && last_digEvent.digEvent == DigEvent.Start && digEvent.digEvent == DigEvent.None) {
                digEvent.digEvent = DigEvent.Cancel;
            }
            if (shouldSyncPlayerEvents) {
                if (last_digEvent.digEvent != digEvent.digEvent || ComponentMiner.DigCellFaceChanged) {
                    ComponentMiner.DigCellFaceChanged = false;
                    last_digEvent = digEvent;
                    ModsManager.HookAction("OnNetworkPlayerDig", loader => loader.OnNetworkPlayerDig(this));
                }
                if (last_interactEvent.interactEvent != interactEvent.interactEvent) {
                    last_interactEvent = interactEvent;
                    ModsManager.HookAction("OnNetworkPlayerInteract", loader => loader.OnNetworkPlayerInteract(this));
                }
                if (last_aimEvent.aimEvent != aimEvent.aimEvent
                    || aimEvent.aimEvent == AimEvent.InProgress && IsAimRayChanged(last_aimEvent.NetAim, aimEvent.NetAim)) {
                    last_aimEvent = aimEvent;
                    ModsManager.HookAction("OnNetworkPlayerAim", loader => loader.OnNetworkPlayerAim(this));
                }
            }
            if (playerInput.Drop
                && ComponentMiner.Inventory != null) {
                bool skipVanilla_ = false;
                ModsManager.HookAction(
                    "UpdatePlayerInputDrop",
                    loader => {
                        loader.OnPlayerInputDrop(this, skipVanilla_, out bool skip);
                        skipVanilla_ |= skip;
                        return false;
                    }
                );
                if (PlayerData.IsMainPlayer && NetworkManager.IsClientRunning) {
                    ModsManager.HookAction("OnNetworkPlayerDrop", loader => loader.OnNetworkPlayerDrop(this));
                    skipVanilla_ = true;
                }
                if (!skipVanilla_) {
                    DoDrop();
                }
            }
            if (!playerInput.PickBlockType.HasValue || flag) {
                return;
            }
            Ray3 pickBlockRay = playerInput.PickBlockType.Value;
            if (TryPickBlock(pickBlockRay, out int pickedSlotIndex)) {
                ModsManager.HookAction(
                    "OnNetworkPlayerPickBlock",
                    loader => loader.OnNetworkPlayerPickBlock(this, pickBlockRay, pickedSlotIndex)
                );
            }
        }

        /// <summary>
        ///     在创造模式中选取方块。网络请求也会调用此方法，但网络请求必须在服务端重新进行射线检测。
        /// </summary>
        /// <param name="ray">选取方块的射线。</param>
        /// <param name="selectedSlotIndex">实际写入的快捷栏槽位。</param>
        /// <param name="displayFeedback">是否显示本地提示和播放提示音。</param>
        /// <param name="preferredSlotIndex">服务端请求指定的槽位；无效时使用正常的选槽逻辑。</param>
        public virtual bool TryPickBlock(
            Ray3 ray,
            out int selectedSlotIndex,
            bool displayFeedback = true,
            int preferredSlotIndex = -1
        ) {
            selectedSlotIndex = -1;
            if (ComponentMiner.Inventory is not ComponentCreativeInventory componentCreativeInventory) {
                return false;
            }
            TerrainRaycastResult? terrainRaycastResult = ComponentMiner.Raycast<TerrainRaycastResult>(
                ray,
                RaycastMode.Digging,
                true,
                false,
                false
            );
            if (!terrainRaycastResult.HasValue) {
                return false;
            }
            long value = Terrain.ReplaceLight(terrainRaycastResult.Value.Value, 0);
            int contents = Terrain.ExtractContents(value);
            Block block = ComponentMiner.RuntimeServices.BlockRegistry.Blocks[contents];
            long pickedValue = 0;
            IEnumerable<long> creativeValues = block.GetCreativeValues();
            if (creativeValues.Contains(value)) {
                pickedValue = value;
            }
            if (pickedValue == 0
                && !block.IsNonDuplicable_(value)) {
                List<BlockDropValue> dropValues = new();
                block.GetDropValues(m_subsystemTerrain, value, 0, int.MaxValue, dropValues, out bool _);
                if (dropValues.Count > 0
                    && dropValues[0].Count > 0) {
                    pickedValue = dropValues[0].Value;
                }
            }
            if (pickedValue == 0) {
                pickedValue = creativeValues.FirstOrDefault();
            }
            if (pickedValue == 0) {
                return false;
            }

            int slotIndex = -1;
            if (preferredSlotIndex >= 0
                && preferredSlotIndex < 10
                && componentCreativeInventory.GetSlotCapacity(preferredSlotIndex, pickedValue) > 0) {
                slotIndex = preferredSlotIndex;
            }
            if (slotIndex < 0) {
                for (int i = 0; i < 10; i++) {
                    if (componentCreativeInventory.GetSlotCapacity(i, pickedValue) > 0
                        && componentCreativeInventory.GetSlotCount(i) > 0
                        && componentCreativeInventory.GetSlotValue(i) == pickedValue) {
                        slotIndex = i;
                        break;
                    }
                }
            }
            if (slotIndex < 0) {
                for (int i = 0; i < 10; i++) {
                    if (componentCreativeInventory.GetSlotCapacity(i, pickedValue) > 0
                        && (componentCreativeInventory.GetSlotCount(i) == 0
                            || componentCreativeInventory.GetSlotValue(i) == 0)) {
                        slotIndex = i;
                        break;
                    }
                }
            }
            if (slotIndex < 0) {
                slotIndex = componentCreativeInventory.ActiveSlotIndex;
            }
            componentCreativeInventory.RemoveSlotItems(slotIndex, int.MaxValue);
            componentCreativeInventory.AddSlotItems(slotIndex, pickedValue, 1);
            componentCreativeInventory.ActiveSlotIndex = slotIndex;
            selectedSlotIndex = slotIndex;
            if (displayFeedback) {
                ComponentGui.DisplaySmallMessage(block.GetDisplayName(m_subsystemTerrain, value), Color.White, false, false);
                m_subsystemAudio.PlaySound("Audio/UI/ButtonClick", 1f, 0f, 0f, 0f);
            }
            return true;
        }

        public override void Load(ValuesDictionary valuesDictionary) {
            base.Load(valuesDictionary);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemPickables = Project.FindSubsystem<SubsystemPickables>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            ComponentGui = Entity.FindComponent<ComponentGui>(true);
            ComponentInput = Entity.FindComponent<ComponentInput>(true);
            ComponentScreenOverlays = Entity.FindComponent<ComponentScreenOverlays>(true);
            ComponentBlockHighlight = Entity.FindComponent<ComponentBlockHighlight>(true);
            ComponentAimingSights = Entity.FindComponent<ComponentAimingSights>(true);
            ComponentMiner = Entity.FindComponent<ComponentMiner>(true);
            m_eating = Entity.FindComponent<ComponentPlayerEating>();
            m_hammerAttack = Entity.FindComponent<ComponentPlayerHammerAttack>();
            ComponentRider = Entity.FindComponent<ComponentRider>(true);
            ComponentSleep = Entity.FindComponent<ComponentSleep>(true);
            ComponentVitalStats = Entity.FindComponent<ComponentVitalStats>(true);
            ComponentSickness = Entity.FindComponent<ComponentSickness>(true);
            ComponentFlu = Entity.FindComponent<ComponentFlu>(true);
            ComponentLevel = Entity.FindComponent<ComponentLevel>(true);
            ComponentClothing = Entity.FindComponent<ComponentClothing>(true);
            ComponentOuterClothingModel = Entity.FindComponent<ComponentOuterClothingModel>(true);
            int playerIndex = valuesDictionary.GetValue<int>("PlayerIndex");
            SubsystemPlayers subsystemPlayers = Project.FindSubsystem<SubsystemPlayers>(true);

            PlayerData ??= subsystemPlayers.m_playersData.FirstOrDefault(d => d.PlayerIndex == playerIndex);
            if (PlayerData == null) {
                int playerEntityCount = Project.Entities.Count(e => e.FindComponent<ComponentPlayer>() != null);
                if (!NetworkManager.IsClientRunning
                    && !NetworkManager.IsServerRunning
                    && subsystemPlayers.m_playersData.Count == 1
                    && playerEntityCount == 1) {
                    PlayerData = subsystemPlayers.m_playersData[0];
                    Log.Warning(
                        $"Repairing stale player index {playerIndex} while loading the only saved player. Using index {PlayerData.PlayerIndex}."
                    );
                    valuesDictionary.SetValue("PlayerIndex", PlayerData.PlayerIndex);
                }
                else {
                    throw new InvalidOperationException($"No player data found for player index {playerIndex}.");
                }
            }
        }

        public override void Save(ValuesDictionary valuesDictionary) {
            base.Save(valuesDictionary);
            valuesDictionary.SetValue("PlayerIndex", PlayerData.PlayerIndex);
        }
    }
}


