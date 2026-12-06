using Engine;

namespace Game {
    public enum HammerChargeAction : byte {
        Begin,
        Release,
        Cancel
    }

    public sealed class HammerChargeState {
        public const float MaxSeconds = 3f;
        public const float TapSeconds = 0.15f;
        public const float MoveFactor = 0.55f;
        public const float RecoverySeconds = 0.55f;
        public const float MaxDamageMultiplier = 3f;
        public const float MinDamage = 1f;
        public const float MinHitChance = 0.50f;
        public const float MaxHitChance = 0.80f;
        public const float StunStartSeconds = 0.75f;
        public const float MinStunSeconds = 1f;
        public const float MaxStunSeconds = 2f;
        public const float StunImmunitySeconds = 3f;
        public const float MaxStunChance = 0.60f;

        private double m_startTime;
        private double m_recoverUntil;
        private int m_slot;
        private long m_value;

        public bool IsCharging { get; private set; }

        public bool TryStart(double now, int slot, long value) {
            if (IsCharging || now < m_recoverUntil) {
                return false;
            }
            m_startTime = now;
            m_slot = slot;
            m_value = value;
            IsCharging = true;
            return true;
        }

        public bool Matches(int slot, long value) => IsCharging && slot == m_slot && value == m_value;

        public float Elapsed(double now) => IsCharging ? (float)Math.Clamp(now - m_startTime, 0, MaxSeconds) : 0f;

        public bool TryRelease(double now, int slot, long value, out float charge) {
            charge = Matches(slot, value) ? GetCharge(Elapsed(now)) : 0f;
            bool released = Matches(slot, value);
            Cancel();
            if (released) {
                m_recoverUntil = now + RecoverySeconds;
            }
            return released;
        }

        public void Cancel() => IsCharging = false;

        public bool InterruptOnDamage(float damage) {
            if (!IsCharging || !(damage > 0f)) {
                return false;
            }
            Cancel();
            return true;
        }

        public static float GetCharge(float seconds) => Math.Clamp((seconds - TapSeconds) / (MaxSeconds - TapSeconds), 0f, 1f);

        public static float GetDamage(float machetePower, float charge) =>
            MathUtils.Lerp(MinDamage, Math.Max(MinDamage, machetePower * MaxDamageMultiplier), MathUtils.Saturate(charge));

        public static float GetHitChance(float charge) =>
            MathUtils.Lerp(MinHitChance, MaxHitChance, MathUtils.Saturate(charge));

        public const float SwingFollowThrough = -0.60f;
        private const float FirstPersonReadyLift = 0.12f;
        private const float FirstPersonReadyYaw = -0.24f;
        private const float HandLiftRadians = 2.05f;
        private const float FirstPersonWindupRadians = 0.68f;
        private const float FirstPersonStrikeRadians = 0.65f;
        private static readonly Vector3 FirstPersonStrikeAxis = new(-0.48f, 0f, -0.8772685f);

        public static Matrix GetFirstPersonHammerTransform(Vector3 rotation, Vector3 offset, float scale, float pose) {
            pose = Math.Clamp(pose, SwingFollowThrough, 1f);
            // Set the head's yaw once in the ready pose, without changing the handle direction.
            Matrix restRotation = Matrix.CreateRotationY(FirstPersonReadyYaw)
                * Matrix.CreateFromYawPitchRoll(rotation.Y, rotation.X, rotation.Z);
            offset.Y += FirstPersonReadyLift;
            if (pose == 0f) {
                restRotation.Translation = offset;
                return restRotation;
            }

            // The handle ends at Y = -0.5 in the shifted HammerBlock mesh, drawn at twice the item scale.
            Vector3 handleEnd = new(0f, -scale, 0f);
            Vector3 anchor = Vector3.TransformNormal(handleEnd, restRotation) + offset;
            Matrix swingRotation;
            if (pose > 0f) {
                // Raise the handle end and pitch the whole hammer back around it, without pushing it forward.
                swingRotation = restRotation * Matrix.CreateRotationX(FirstPersonWindupRadians * pose);
                anchor.Y += pose * (0.17f + 0.10f * pose);
            }
            else {
                swingRotation = restRotation * Matrix.CreateFromAxisAngle(FirstPersonStrikeAxis, FirstPersonStrikeRadians * pose);
                // Extend the hand forward and down into the strike rather than pulling it into the lens.
                anchor.Y += 0.28f * pose;
                anchor.Z += 0.60f * pose;
            }
            swingRotation.Translation = anchor - Vector3.TransformNormal(handleEnd, swingRotation);
            return swingRotation;
        }

        public static float GetHandLiftAngle(float pose) => HandLiftRadians * Math.Clamp(pose, SwingFollowThrough, 1f);

        public const float SwingImpactSeconds = 0.11f;
        public const float SwingAnimationSeconds = 0.48f;

        public static float GetSwingPose(float windup, float seconds) {
            if (seconds <= SwingImpactSeconds) {
                float t = MathUtils.Saturate(seconds / SwingImpactSeconds);
                // Start moving on release and accelerate into the end of the strike.
                return MathUtils.Lerp(windup, SwingFollowThrough, t * (0.65f + 0.35f * t));
            }
            float recovery = MathUtils.Saturate((seconds - SwingImpactSeconds) / (SwingAnimationSeconds - SwingImpactSeconds));
            return MathUtils.Lerp(SwingFollowThrough, 0f, EaseHammerPose(recovery));
        }

        public static float GetSwingViewPitch(float windup, float seconds) {
            if (seconds <= 0f || seconds >= SwingAnimationSeconds) {
                return 0f;
            }
            float dip = seconds <= SwingImpactSeconds
                ? EaseHammerPose(seconds / SwingImpactSeconds)
                : 1f - EaseHammerPose((seconds - SwingImpactSeconds) / (SwingAnimationSeconds - SwingImpactSeconds));
            // Negative pitch tilts the camera down. Keep tap swings subtler than fully wound strikes.
            return -MathUtils.DegToRad(MathUtils.Lerp(1.5f, 4f, MathUtils.Saturate(windup))) * dip;
        }

        public static float GetWindupProgress(float seconds) {
            float initial = MathUtils.Saturate(seconds / 0.5f);
            float drawBack = MathUtils.Saturate(seconds / MaxSeconds);
            // Show the start of the lift quickly without spending most of the arc in the first few frames.
            return 0.20f * EaseHammerPose(initial) + 0.80f * EaseHammerPose(drawBack);
        }

        private static float EaseHammerPose(float t) => t * t * (3f - 2f * t);

        private static float GetStunStrength(float charge) {
            float threshold = GetCharge(StunStartSeconds);
            return Math.Clamp((charge - threshold) / (1f - threshold), 0f, 1f);
        }

        public static float GetStunDuration(float randomFraction) =>
            MathUtils.Lerp(MinStunSeconds, MaxStunSeconds, MathUtils.Saturate(randomFraction));

        public static float GetStunChance(float charge) => MaxStunChance * GetStunStrength(charge);

        public static Vector3 GetStunViewAngles(float duration, float remaining) {
            if (duration <= 0f || remaining <= 0f) {
                return Vector3.Zero;
            }
            float t = Math.Clamp(1f - remaining / duration, 0f, 1f);
            float settle = 1f - t * t * (3f - 2f * t);
            float weight = Math.Clamp(t / 0.10f, 0f, 1f) * settle * Math.Clamp(duration / 0.6f, 0f, 1f);
            // Yaw sweeps past center while pitch and roll settle back to the original view.
            return weight * new Vector3(0.28f * MathF.Cos(t * 4.8f), -0.13f * MathF.Cos(t * 3.8f), 0.20f * MathF.Cos(t * 5.4f));
        }

        public static float GetStunBlackoutFactor(float duration, float remaining) {
            if (duration <= 0f || remaining <= 0f) {
                return 0f;
            }
            float elapsed = Math.Max(0f, duration - remaining);
            // Quickly darken, then recover within this stun. Short stuns use a weaker pulse.
            float riseTime = Math.Min(0.04f, duration * 0.25f);
            float fade = Math.Clamp(elapsed / riseTime, 0f, 1f) * Math.Clamp(remaining / (duration - riseTime), 0f, 1f);
            return Math.Clamp(duration / 0.35f, 0f, 1f) * fade;
        }

        public static float GetFoodCost(float charge) => 0.005f + 0.020f * charge;
    }
}
