using Engine;

namespace Game {
    public partial class ComponentPlayer {
        private readonly HammerChargeState m_hammerCharge = new();
        private bool m_hammerFullSoundPlayed;
        private double? m_remoteHammerWindupStart;
        private double m_hammerSwingStart = double.NegativeInfinity;
        private float m_hammerSwingWindup;

        internal float HammerPose {
            get {
                if (!ComponentMiner.IsHoldingIronHammer || ComponentHealth.Health <= 0f || ComponentLocomotion.HammerStunActive) {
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

        internal float HammerSwingViewPitch => ComponentMiner.IsHoldingIronHammer && ComponentHealth.Health > 0f
            && !ComponentLocomotion.HammerStunActive && !m_hammerCharge.IsCharging
            ? HammerChargeState.GetSwingViewPitch(m_hammerSwingWindup, (float)(m_subsystemTime.GameTime - m_hammerSwingStart))
            : 0f;

        private bool CanChargeHammer => ComponentMiner.IsHoldingIronHammer
            && ComponentHealth.Health > 0f && ComponentLocomotion.StunTime <= 0f
            && !ComponentSleep.IsSleeping && ComponentRider.Mount == null;

        internal void InterruptHammerChargeOnDamage(float damage) {
            if (m_hammerCharge.InterruptOnDamage(damage) && !NetworkManager.IsClientRunning) {
                // The server cancels the attack; the replicated injury stops the affected client's pose.
                SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
            }
        }

        private void UpdateHammerAttack(ref PlayerInput input) {
            double now = m_subsystemTime.GameTime;
            int slot = ComponentMiner.Inventory?.ActiveSlotIndex ?? -1;
            int value = ComponentMiner.ActiveBlockValue;
            bool holdingHammer = ComponentMiner.IsHoldingIronHammer;
            if (PlayerData.IsMainPlayer) {
                bool hasInput = input.HeldAttackViewRay.HasValue && ComponentInput.AllowHandleInput && !ComponentInput.GameplayInputBlocked
                    && ComponentGui.ModalPanelWidget == null && !DialogsManager.HasDialogs(GuiWidget);
                if (m_hammerCharge.IsCharging) {
                    if (!CanChargeHammer || !hasInput || !m_hammerCharge.Matches(slot, value) || input.Interact.HasValue || input.Drop) {
                        m_hammerCharge.Cancel();
                        SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
                    }
                    else if (!input.IsAttackHeld) {
                        Ray3 ray = input.HeldAttackViewRay.Value;
                        float windup = HammerChargeState.GetWindupProgress(m_hammerCharge.Elapsed(now));
                        if (m_hammerCharge.TryRelease(now, slot, value, out float charge) && ComponentMiner.CanSwingIronHammer()) {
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
                    && !input.Interact.HasValue && !input.Drop && ComponentMiner.CanSwingIronHammer()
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
                    m_subsystemAudio.PlaySound("Audio/HammerCock", 0.6f, 0.25f, ComponentBody.Position, 4f, false);
                }
            }
        }

        private void SendHammerCharge(HammerChargeAction action, Vector3 direction, float charge) {
            if (NetworkManager.IsClientRunning || NetworkManager.IsServerRunning) {
                ModsManager.HookAction("OnNetworkHammerCharge", loader => loader.OnNetworkHammerCharge(this, action, direction, charge));
            }
        }

        public bool ApplyNetworkHammerCharge(HammerChargeAction action, Vector3 direction, ref float charge, bool authoritative) {
            double now = m_subsystemTime.GameTime;
            int slot = ComponentMiner.Inventory?.ActiveSlotIndex ?? -1;
            int value = ComponentMiner.ActiveBlockValue;
            switch (action) {
                case HammerChargeAction.Begin:
                    if (authoritative) {
                        if (!CanChargeHammer || !ComponentMiner.CanSwingIronHammer() || !m_hammerCharge.TryStart(now, slot, value)) {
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
                            || !ComponentMiner.CanSwingIronHammer() || !float.IsFinite(lengthSquared) || lengthSquared < 0.001f) {
                            SendHammerCharge(HammerChargeAction.Cancel, Vector3.Zero, 0f);
                            return false;
                        }
                        charge = Math.Min(timeCharge, charge);
                        ApplyHammerSwing(new Ray3(ComponentCreatureModel.EyePosition, Vector3.Normalize(direction)), charge);
                    }
                    ShowHammerSwing(charge, windup);
                    return true;
                default:
                    return false;
            }
        }

        private void ApplyHammerSwing(Ray3 ray, float charge) {
            WorldSettings settings = m_subsystemGameInfo.WorldSettings;
            if (settings.GameMode != GameMode.Creative && settings.AreAdventureSurvivalMechanicsEnabled) {
                ComponentVitalStats.Food -= HammerChargeState.GetFoodCost(charge);
            }
            ComponentMiner.HitWithIronHammer(ray, charge);
        }

        private void ShowHammerWindup() {
            m_hammerFullSoundPlayed = false;
            m_subsystemAudio.PlaySound("Audio/HammerCock", 0.5f, -0.35f, ComponentBody.Position, 4f, false);
        }

        private void ShowHammerSwing(float charge, float windup) {
            m_hammerSwingStart = m_subsystemTime.GameTime;
            m_hammerSwingWindup = windup;
            m_subsystemAudio.PlaySound("Audio/Swoosh", 0.65f + 0.35f * charge, -0.1f - 0.35f * charge, ComponentBody.Position, 5f, false);
        }
    }
}
