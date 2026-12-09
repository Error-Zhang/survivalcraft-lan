using Engine;
using GameEntitySystem;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("PlayerHammerAttack")]
    public sealed class ComponentPlayerHammerAttack : Component {
        private ComponentPlayer m_player;
        private ComponentMiner m_miner;
        private ComponentInput m_input;
        private ComponentHealth m_health;
        private ComponentSleep m_sleep;
        private ComponentGui m_gui;
        private ComponentRider m_rider;
        private ComponentLocomotion m_locomotion;
        private ComponentVitalStats m_vitalStats;
        private ComponentBody m_body;
        private ComponentCreatureModel m_model;
        private SubsystemTime m_subsystemTime;
        private SubsystemAudio m_subsystemAudio;
        private SubsystemGameInfo m_subsystemGameInfo;

        public override void Load(ValuesDictionary valuesDictionary) {
            m_player = Entity.FindComponent<ComponentPlayer>(true);
            m_miner = Entity.FindComponent<ComponentMiner>(true);
            m_input = Entity.FindComponent<ComponentInput>(true);
            m_health = Entity.FindComponent<ComponentHealth>(true);
            m_sleep = Entity.FindComponent<ComponentSleep>(true);
            m_gui = Entity.FindComponent<ComponentGui>(true);
            m_rider = Entity.FindComponent<ComponentRider>(true);
            m_locomotion = Entity.FindComponent<ComponentLocomotion>(true);
            m_vitalStats = Entity.FindComponent<ComponentVitalStats>(true);
            m_body = Entity.FindComponent<ComponentBody>(true);
            m_model = Entity.FindComponent<ComponentCreatureModel>(true);
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemGameInfo = Project.FindSubsystem<SubsystemGameInfo>(true);
        }

        private readonly HammerChargeState m_hammerCharge = new();
        private bool m_hammerFullSoundPlayed;
        private double? m_remoteHammerWindupStart;
        private double m_hammerSwingStart = double.NegativeInfinity;
        private float m_hammerSwingWindup;

        internal float Pose {
            get {
                if (!m_miner.IsHoldingIronHammer || m_health.Health <= 0f || m_locomotion.HammerStunActive) {
                    return 0f;
                }
                double now = m_subsystemTime.GameTime;
                if (m_hammerCharge.IsCharging) {
                    return HammerChargeState.GetWindupProgress(m_hammerCharge.Elapsed(now));
                }
                if (m_remoteHammerWindupStart.HasValue) {
                    return HammerChargeState.GetWindupProgress((float)(now - m_remoteHammerWindupStart.Value));
                }
                return HammerChargeState.GetSwingPose(m_hammerSwingWindup, (float)(now - m_hammerSwingStart));
            }
        }

        internal float SwingViewPitch => m_miner.IsHoldingIronHammer && m_health.Health > 0f
            && !m_locomotion.HammerStunActive && !m_hammerCharge.IsCharging
            ? HammerChargeState.GetSwingViewPitch(m_hammerSwingWindup, (float)(m_subsystemTime.GameTime - m_hammerSwingStart))
            : 0f;

        private bool CanChargeHammer => m_miner.IsHoldingIronHammer
            && m_health.Health > 0f && m_locomotion.StunTime <= 0f
            && !m_sleep.IsSleeping && m_rider.Mount == null;

        internal void InterruptOnDamage(float damage) {
            if (m_hammerCharge.InterruptOnDamage(damage) && !NetworkManager.IsClientRunning) {
                // The server cancels the attack; the replicated injury stops the affected client's pose.
                SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
            }
        }

        internal void UpdateInput(ref PlayerInput input) {
            double now = m_subsystemTime.GameTime;
            int slot = m_miner.Inventory?.ActiveSlotIndex ?? -1;
            long value = m_miner.ActiveBlockValue;
            bool holdingHammer = m_miner.IsHoldingIronHammer;
            if (m_player.PlayerData.IsMainPlayer) {
                bool hasInput = input.HeldAttackViewRay.HasValue && m_input.AllowHandleInput && !m_input.GameplayInputBlocked
                    && m_gui.ModalPanelWidget == null && !DialogsManager.HasDialogs(m_player.GuiWidget);
                if (m_hammerCharge.IsCharging) {
                    if (!CanChargeHammer || !hasInput || !m_hammerCharge.Matches(slot, value) || input.Interact.HasValue || input.Drop) {
                        m_hammerCharge.Cancel();
                        SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
                    }
                    else if (!input.IsAttackHeld) {
                        Ray3 ray = input.HeldAttackViewRay.Value;
                        float windup = HammerChargeState.GetWindupProgress(m_hammerCharge.Elapsed(now));
                        if (m_hammerCharge.TryRelease(now, slot, value, out float charge) && m_miner.CanSwingIronHammer()) {
                            ShowHammerSwing(charge, windup);
                            if (!NetworkManager.IsClientRunning) {
                                ApplyHammerSwing(ray, charge);
                            }
                            SendHammerCharge(HammerChargeAction.Release, ray.Direction, charge);
                        }
                        else {
                            SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
                        }
                    }
                }
                else if (CanChargeHammer && hasInput && input.Hit.HasValue && input.IsAttackHeld
                    && !input.Interact.HasValue && !input.Drop && m_miner.CanSwingIronHammer()
                    && m_hammerCharge.TryStart(now, slot, value)) {
                    ShowHammerWindup();
                    SendHammerCharge(HammerChargeAction.Begin, Vector3.Zero, 0f);
                }
                if (holdingHammer) {
                    input.Hit = null;
                    input.Dig = null;
                }
                if (m_hammerCharge.IsCharging) {
                    input.Move *= HammerChargeState.MoveFactor;
                    input.CrouchMove *= HammerChargeState.MoveFactor;
                    input.VrMove *= HammerChargeState.MoveFactor;
                    input.Sprint = false;
                    input.Aim = null;
                }
            }
            else if (m_hammerCharge.IsCharging && (!CanChargeHammer || !m_hammerCharge.Matches(slot, value))) {
                m_hammerCharge.Cancel();
                SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
            }

            if (m_hammerCharge.IsCharging || m_remoteHammerWindupStart.HasValue) {
                float elapsed = m_remoteHammerWindupStart.HasValue
                    ? (float)(now - m_remoteHammerWindupStart.Value)
                    : m_hammerCharge.Elapsed(now);
                if (elapsed >= HammerChargeState.MaxSeconds && !m_hammerFullSoundPlayed) {
                    m_hammerFullSoundPlayed = true;
                    m_subsystemAudio.PlaySound("Audio/HammerCock", 0.6f, 0.25f, m_body.Position, 4f, false);
                }
            }
        }

        private void SendHammerCharge(HammerChargeAction action, Vector3 direction, float charge) {
            if (NetworkManager.IsClientRunning || NetworkManager.IsServerRunning) {
                ModsManager.HookAction("OnNetworkHammerCharge", loader => loader.OnNetworkHammerCharge(m_player, action, direction, charge));
            }
        }

        public bool ApplyNetworkCharge(HammerChargeAction action, Vector3 direction, ref float charge, bool authoritative) {
            double now = m_subsystemTime.GameTime;
            int slot = m_miner.Inventory?.ActiveSlotIndex ?? -1;
            long value = m_miner.ActiveBlockValue;
            switch (action) {
                case HammerChargeAction.Begin:
                    if (authoritative) {
                        if (!CanChargeHammer || !m_miner.CanSwingIronHammer() || !m_hammerCharge.TryStart(now, slot, value)) {
                            return false;
                        }
                    }
                    else {
                        // Inventory replication may arrive separately. Keep the action and render it only once a hammer is held.
                        m_remoteHammerWindupStart = now;
                    }
                    ShowHammerWindup();
                    return true;
                case HammerChargeAction.Cancel:
                    m_hammerCharge.Cancel();
                    m_remoteHammerWindupStart = null;
                    return true;
                case HammerChargeAction.Release:
                    float windup = m_remoteHammerWindupStart is double start
                        ? HammerChargeState.GetWindupProgress((float)(now - start))
                        : HammerChargeState.GetWindupProgress(m_hammerCharge.Elapsed(now));
                    m_remoteHammerWindupStart = null;
                    if (!float.IsFinite(charge) || charge < 0f || charge > 1f) {
                        return false;
                    }
                    if (authoritative) {
                        float lengthSquared = direction.LengthSquared();
                        if (!m_hammerCharge.TryRelease(now, slot, value, out float timeCharge) || !CanChargeHammer
                            || !m_miner.CanSwingIronHammer() || !float.IsFinite(lengthSquared) || lengthSquared < 0.001f) {
                            SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
                            return false;
                        }
                        charge = Math.Min(timeCharge, charge);
                        ApplyHammerSwing(new Ray3(m_model.EyePosition, Vector3.Normalize(direction)), charge);
                    }
                    ShowHammerSwing(charge, windup);
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyHammerSwing(Ray3 ray, float charge) {
            WorldSettings settings = m_subsystemGameInfo.WorldSettings;
            if (settings.Rules.GameMode != GameMode.Creative && settings.Rules.AreAdventureSurvivalMechanicsEnabled) {
                float strength = m_vitalStats.SurvivalState.EffectiveStrength;
                float costFactor = MathUtils.Lerp(1.2f, 0.8f, (strength - 1f) / 9f);
                m_vitalStats.Food -= HammerChargeState.GetFoodCost(charge) * costFactor;
            }
            m_miner.HitWithIronHammer(ray, charge);
        }

        private void ShowHammerWindup() {
            m_hammerFullSoundPlayed = false;
            m_subsystemAudio.PlaySound("Audio/HammerCock", 0.5f, -0.35f, m_body.Position, 4f, false);
        }

        private void ShowHammerSwing(float charge, float windup) {
            m_hammerSwingStart = m_subsystemTime.GameTime;
            m_hammerSwingWindup = windup;
            m_subsystemAudio.PlaySound("Audio/Swoosh", 0.65f + 0.35f * charge, -0.1f - 0.35f * charge, m_body.Position, 5f, false);
        }
    }
}
