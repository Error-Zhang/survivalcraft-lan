using Engine;
using Engine.Audio;
using GameEntitySystem;
using TemplatesDatabase;
using Survivalcraft.Simulation.Food;

namespace Game {
    [ComponentTemplate("PlayerEating")]
    public sealed class ComponentPlayerEating : Component {
        private ComponentPlayer m_player;
        private ComponentMiner m_miner;
        private ComponentInput m_input;
        private ComponentHealth m_health;
        private ComponentSleep m_sleep;
        private ComponentGui m_gui;
        private ComponentVitalStats m_vitalStats;
        private ComponentSickness m_sickness;
        private ComponentBody m_body;
        private ComponentCreatureModel m_model;
        private SubsystemTime m_subsystemTime;
        private SubsystemAudio m_subsystemAudio;
        private SubsystemPickables m_subsystemPickables;
        private SubsystemTerrain m_subsystemTerrain;
        private SubsystemParticles m_subsystemParticles;
        private SubsystemFoodInstances m_subsystemFoodInstances;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_player = Entity.FindComponent<ComponentPlayer>(true);
            m_miner = Entity.FindComponent<ComponentMiner>(true);
            m_input = Entity.FindComponent<ComponentInput>(true);
            m_health = Entity.FindComponent<ComponentHealth>(true);
            m_sleep = Entity.FindComponent<ComponentSleep>(true);
            m_gui = Entity.FindComponent<ComponentGui>(true);
            m_vitalStats = Entity.FindComponent<ComponentVitalStats>(true);
            m_sickness = Entity.FindComponent<ComponentSickness>(true);
            m_body = Entity.FindComponent<ComponentBody>(true);
            m_model = Entity.FindComponent<ComponentCreatureModel>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemPickables = Project.FindSubsystem<SubsystemPickables>(true);
            m_subsystemTerrain = Project.FindSubsystem<SubsystemTerrain>(true);
            m_subsystemParticles = Project.FindSubsystem<SubsystemParticles>(true);
            m_subsystemFoodInstances = Project.FindSubsystem<SubsystemFoodInstances>(true);
        }

        private const float EatDuration = 1.35f;
        private const float BiteInterval = 0.29f;
        private const string ChewingSound = "Audio/Creatures/HumanEat/HumanEat1";
        private int m_foodSlot = -1;
        private long m_heldFood;
        private float m_eatingTime;
        private float m_nextBiteTime;
        private double m_nextNetworkEatTime;
        private Sound m_eatingSound;

        internal bool UpdateInput(PlayerInput input, float dt, bool interacted) {
            IInventory inventory = m_miner.Inventory;
            Ray3? useRay = input.Aim.HasValue && m_input.IsControlledByTouch && input.Dig.HasValue ? input.Dig : input.Aim;
            if (!useRay.HasValue || interacted || input.Hit.HasValue || input.Drop || inventory == null
                || m_health.Health <= 0f || m_sleep.SleepFactor > 0f
                || m_gui.ModalPanelWidget != null || DialogsManager.HasDialogs(m_player.GuiWidget)) {
                ResetEating();
                return false;
            }

            int slot = inventory.ActiveSlotIndex;
            long value = m_miner.ActiveBlockValue;
            Block block = m_miner.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
            if (slot < 0 || !CanEatHeldFood(block, value)
                || m_miner.Raycast(useRay.Value, RaycastMode.Interaction) is not Ray3) {
                ResetEating();
                return false;
            }

            if (slot != m_foodSlot || value != m_heldFood) {
                ResetEating();
                m_foodSlot = slot;
                m_heldFood = value;
                m_nextBiteTime = 0.25f;
            }

            float previousTime = m_eatingTime;
            m_eatingTime += dt;
            if (!GameRuntimeServices.IsHeadless
                && previousTime < 0.18f
                && m_eatingTime >= 0.18f
                && SettingsManager.SoundsVolume > 0f) {
                m_eatingSound ??= new Sound(ContentManager.Get<SoundBuffer>(ChewingSound));
                m_eatingSound.Volume = 0.75f * SettingsManager.SoundsVolume;
                m_eatingSound.Pitch = 1.85f;
                m_eatingSound.Play();
            }
            float lift = MathUtils.Saturate(m_eatingTime / 0.2f);
            float bob = MathF.Sin(m_eatingTime * MathF.Tau / BiteInterval) * 0.025f;
            if (m_input.IsControlledByVr && Entity.FindComponent<ComponentVrHandsModel>() is { } vrHands) {
                vrHands.ItemOffsetOrder = new Vector3(-0.04f, 0.10f + bob, 0.03f) * lift;
                vrHands.ItemRotationOrder = new Vector3(-0.25f, 0f, 0f) * lift;
            }
            else if (Entity.FindComponent<ComponentFirstPersonModel>() is { } firstPerson) {
                firstPerson.ItemOffsetOrder = new Vector3(-0.30f, 0.34f + bob, 0.10f) * lift;
                firstPerson.ItemRotationOrder = new Vector3(-0.28f, 0.10f, -0.30f) * lift;
            }
            m_model.AimHandAngleOrder = (1.45f + 3f * bob) * lift;
            m_model.InHandItemRotationOrder = new Vector3(-0.45f, 0f, 0.15f) * lift;

            if (m_eatingTime >= m_nextBiteTime && m_eatingTime < EatDuration) {
                m_nextBiteTime += BiteInterval;
                ShowFoodCrumbs(value);
            }

            if (m_eatingTime >= EatDuration) {
                bool isClient = NetworkManager.IsClientRunning;
                bool eatenOrRequested = isClient || TryEatHeldFood(slot, value);
                if (eatenOrRequested && (isClient || NetworkManager.IsServerRunning)) {
                    Vector3 direction = useRay.Value.Direction;
                    ModsManager.HookAction("OnNetworkPlayerEat", loader => loader.OnNetworkPlayerEat(m_player, slot, value, direction));
                }
                ResetEating();
            }
            return true;
        }

        private bool CanEatHeldFood(Block block, long value) {
            if (value == 0 || block.IsAimable_(value)) {
                return false;
            }
            FoodDefinition food = FoodDefinitionProvider.Get(block, value);
            if (m_subsystemFoodInstances.TryGet(value, out FoodInstance cookedFood)) {
                return cookedFood.Values.Energy > 0f && m_vitalStats.Food < 0.98f;
            }
            bool effectOnly = food.Tags.Contains("medicine")
                || food.Tags.Contains("alcohol")
                || food.Tags.Contains("seasoning")
                || food.Tags.Contains("liquid");
            return (food.Values.Energy > 0f || effectOnly)
                && (effectOnly || m_vitalStats.Food < 0.98f)
                && (!m_sickness.IsSick || food.Values.Safety >= 1f);
        }

        private void ResetEating() {
            if (m_foodSlot >= 0) {
                m_eatingSound?.Stop();
            }
            m_foodSlot = -1;
            m_heldFood = 0;
            m_eatingTime = 0f;
        }

        public bool TryEatNetworkFood(int slot, long value, Vector3 direction) {
            float directionLength = direction.LengthSquared();
            if (!m_player.PlayerData.IsReadyForPlaying || m_health.Health <= 0f || m_sleep.SleepFactor > 0f
                || m_subsystemTime.GameTime < m_nextNetworkEatTime || !float.IsFinite(directionLength) || directionLength < 1E-06f
                || m_miner.Raycast(new Ray3(m_model.EyePosition, direction), RaycastMode.Interaction) is not Ray3) {
                return false;
            }
            if (!TryEatHeldFood(slot, value)) {
                return false;
            }
            m_nextNetworkEatTime = m_subsystemTime.GameTime + EatDuration - 0.2f;
            return true;
        }

        private bool TryEatHeldFood(int slot, long value) {
            IInventory inventory = m_miner.Inventory;
            if (inventory == null || slot != inventory.ActiveSlotIndex || slot < 0 || slot >= inventory.SlotsCount
                || inventory.GetSlotValue(slot) != value || inventory.GetSlotCount(slot) < 1) {
                return false;
            }
            BlockRegistrySnapshot blockRegistry = m_miner.RuntimeServices.BlockRegistry;
            Block block = blockRegistry.Blocks[Terrain.ExtractContents(value)];
            if (!CanEatHeldFood(block, value)
                || (block is ICustomFoodConsumption custom && custom.Consume(m_vitalStats, value))) {
                return false;
            }
            bool eaten;
            if (m_subsystemFoodInstances.TryGet(value, out FoodInstance cookedFood)) {
                eaten = m_vitalStats.Eat(cookedFood);
            }
            else {
                eaten = m_player.PlayerData.IsMainPlayer
                    ? m_vitalStats.EatWithoutSound(value)
                    : m_vitalStats.Eat(value);
            }
            if (!eaten) {
                return false;
            }
            if (cookedFood != null) {
                m_subsystemFoodInstances.Remove(value);
            }
            if (inventory is not ComponentCreativeInventory && inventory.GetSlotValue(slot) == value
                && inventory.RemoveSlotItems(slot, 1) == 1 && block is BucketBlock) {
                int emptyBucket = blockRegistry.GetBlockIndex<EmptyBucketBlock>();
                if (inventory.GetSlotCount(slot) == 0 && inventory.GetSlotCapacity(slot, emptyBucket) > 0) {
                    inventory.AddSlotItems(slot, emptyBucket, 1);
                }
                else if (ComponentInventoryBase.AcquireItems(inventory, emptyBucket, 1) > 0) {
                    m_subsystemPickables.AddPickable(emptyBucket, 1, m_body.Position + Vector3.UnitY, null, null, Entity);
                }
            }
            return true;
        }

        public void ShowNetworkEating(long value) {
            if (!GameRuntimeServices.IsHeadless) {
                m_subsystemAudio.PlaySound(ChewingSound, 0.7f, 0.89f, m_body.Position, 2f, 0f);
            }
            ShowFoodCrumbs(value);
        }

        private void ShowFoodCrumbs(long value) {
            if (GameRuntimeServices.IsHeadless) {
                return;
            }
            Block block = m_miner.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(value)];
            if (block is BucketBlock) {
                return;
            }
            Matrix eye = Matrix.CreateFromQuaternion(m_model.EyeRotation);
            Vector3 position = m_model.EyePosition + 0.52f * eye.Forward + 0.13f * eye.Right - 0.18f * eye.Up;
            ParticleSystemBase crumbs = block.CreateDebrisParticleSystem(m_subsystemTerrain, position, value, 0.12f);
            if (crumbs != null) {
                m_subsystemParticles.AddParticleSystem(crumbs);
            }
        }

        public override void OnEntityRemoved() {
            ResetEating();
            Utilities.Dispose(ref m_eatingSound);
        }

        public override void Dispose() {
            Utilities.Dispose(ref m_eatingSound);
        }
    }
}
