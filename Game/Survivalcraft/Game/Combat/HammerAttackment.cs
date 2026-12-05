using Engine;
using GameEntitySystem;

namespace Game {
    public sealed class HammerAttackment : MeleeAttackment {
        private readonly float m_charge;

        public HammerAttackment(ComponentBody target, Entity attacker, Vector3 hitPoint, Vector3 hitDirection, float attackPower, float charge)
            : base(target, attacker, hitPoint, hitDirection, attackPower) {
            m_charge = charge;
            StunTimeSet = HammerChargeState.GetStunDuration(m_random.Float(0f, 1f));
            AllowImpulseAndStunWhenDamageIsZero = false;
        }

        public override void ProcessAttackmentToCreature(out float injuryAmount) {
            ComponentHealth health = Target.FindComponent<ComponentHealth>();
            float before = health?.Health ?? 0f;
            base.ProcessAttackmentToCreature(out injuryAmount);
            if (health != null && health.Health < before) {
                Target.FindComponent<ComponentCreatureSounds>()?.PlayPainSound();
            }
        }

        public override void StunTarget() {
            float duration = Math.Clamp(StunTimeSet ?? 0f, 0f, HammerChargeState.MaxStunSeconds);
            if (ImpulseFactor <= 0f || duration <= 0f || NetworkManager.IsClientRunning
                || Target.FindComponent<ComponentHealth>() is not { Health: > 0f }
                || Target.FindComponent<ComponentLocomotion>() is not { } locomotion) {
                return;
            }
            if (locomotion.HammerStunProtected || !m_random.Bool(HammerChargeState.GetStunChance(m_charge))
                || !locomotion.ApplyHammerStun(duration)) {
                return;
            }
            HammerStunVisual.Show(TargetBody, duration);
            if (!NetworkManager.IsServerRunning) {
                return;
            }
            BoundingBox box = TargetBody.BoundingBox;
            Vector3 position = new((box.Min.X + box.Max.X) * 0.5f, box.Max.Y + 0.15f, (box.Min.Z + box.Max.Z) * 0.5f);
            Target.Project.FindSubsystem<SubsystemParticles>()?.AddParticleSystem(
                new HitValueParticleSystem(position, 0.25f * Vector3.UnitY, new Color(255, 216, 90),
                    LanguageControl.Get("HammerCharge", "Stunned"), false) {
                    HammerStunTargetId = Target.Id,
                    HammerStunDuration = duration
                });
        }
    }
}
