using GameEntitySystem;
using System;
using TemplatesDatabase;

namespace Game {
    [ComponentTemplate("CreatureSounds")]
    public class ComponentCreatureSounds : Component {
        public enum SoundKind : byte {
            Idle,
            RareIdle,
            Pain,
            Moan,
            Sneeze,
            Cough,
            Puke,
            Attack
        }

        public SubsystemTime m_subsystemTime;

        public SubsystemAudio m_subsystemAudio;

        public SubsystemSoundMaterials m_subsystemSoundMaterials;

        public ComponentCreature m_componentCreature;

        public Random m_random = new();

        public string m_idleSound;

        public string m_rareIdleSound;
        public string m_painSound;

        public string m_moanSound;

        public string m_sneezeSound;

        public string m_coughSound;

        public string m_pukeSound;

        public string m_attackSound;

        public float m_idleSoundMinDistance;

        public float m_rareIdleSoundMinDistance;

        public float m_rareIdleSoundProbability;

        public float m_painSoundMinDistance;

        public float m_moanSoundMinDistance;

        public float m_sneezeSoundMinDistance;

        public float m_coughSoundMinDistance;

        public float m_pukeSoundMinDistance;

        public float m_attackSoundMinDistance;

        public double m_lastSoundTime = -1000.0;

        public double m_lastCoughingSoundTime = -1000.0;

        public double m_lastPukeSoundTime = -1000.0;

        public virtual void PlayIdleSound(bool skipIfRecentlyPlayed) {
            PlayIdleSound(skipIfRecentlyPlayed, false);
        }

        public virtual void PlayIdleSound(bool skipIfRecentlyPlayed, bool fromNetwork) {
            bool rare = !string.IsNullOrEmpty(m_rareIdleSound) && m_random.Bool(m_rareIdleSoundProbability);
            PlaySound(rare ? SoundKind.RareIdle : SoundKind.Idle, fromNetwork, skipIfRecentlyPlayed ? 12.0 : 1.0);
        }

        public virtual void PlayPainSound() {
            PlayPainSound(false);
        }

        public virtual void PlayPainSound(bool fromNetwork) {
            PlaySound(SoundKind.Pain, fromNetwork);
        }

        public virtual void PlayMoanSound() {
            PlayMoanSound(false);
        }

        public virtual void PlayMoanSound(bool fromNetwork) {
            PlaySound(SoundKind.Moan, fromNetwork);
        }

        public virtual void PlaySneezeSound() {
            PlaySneezeSound(false);
        }

        public virtual void PlaySneezeSound(bool fromNetwork) {
            PlaySound(SoundKind.Sneeze, fromNetwork);
        }

        public void PlayCoughSound() {
            PlayCoughSound(false);
        }

        public void PlayCoughSound(bool fromNetwork) {
            PlaySound(SoundKind.Cough, fromNetwork);
        }

        public virtual void PlayPukeSound() {
            PlayPukeSound(false);
        }

        public virtual void PlayPukeSound(bool fromNetwork) {
            PlaySound(SoundKind.Puke, fromNetwork);
        }

        public virtual void PlayAttackSound() {
            PlayAttackSound(false);
        }

        public virtual void PlayAttackSound(bool fromNetwork) {
            PlaySound(SoundKind.Attack, fromNetwork);
        }

        public void PlayReplicatedSound(SoundKind kind) {
            PlaySound(kind, fromNetwork: true);
        }

        private void PlaySound(SoundKind kind, bool fromNetwork, double cooldown = 1.0) {
            bool isPlayer = m_componentCreature is ComponentPlayer;
            if (!isPlayer && NetworkManager.IsClientRunning && !fromNetwork) {
                return;
            }

            (string directory, float minDistance) = kind switch {
                SoundKind.Idle => (m_idleSound, m_idleSoundMinDistance),
                SoundKind.RareIdle => (m_rareIdleSound, m_rareIdleSoundMinDistance),
                SoundKind.Pain => (m_painSound, m_painSoundMinDistance),
                SoundKind.Moan => (m_moanSound, m_moanSoundMinDistance),
                SoundKind.Sneeze => (m_sneezeSound, m_sneezeSoundMinDistance),
                SoundKind.Cough => (m_coughSound, m_coughSoundMinDistance),
                SoundKind.Puke => (m_pukeSound, m_pukeSoundMinDistance),
                SoundKind.Attack => (m_attackSound, m_attackSoundMinDistance),
                _ => default
            };
            ref double lastSoundTime = ref (kind == SoundKind.Cough
                ? ref m_lastCoughingSoundTime
                : ref kind == SoundKind.Puke ? ref m_lastPukeSoundTime : ref m_lastSoundTime);
            double now = m_subsystemTime.GameTime;
            // 服务端已检查生物声音的冷却。多个事件连续抵达时仍各自播放。
            if (string.IsNullOrEmpty(directory) || ((!fromNetwork || isPlayer) && !(now > lastSoundTime + cooldown))) {
                return;
            }

            lastSoundTime = now;
            m_subsystemAudio.PlayRandomSound(directory, 1f, m_random.Float(-0.1f, 0.1f), m_componentCreature.ComponentBody.Position, minDistance, autoDelay: false);
            if (!fromNetwork && !isPlayer && NetworkManager.IsServerRunning) {
                ModsManager.HookAction("OnNetworkCreatureSound", loader => loader.OnNetworkCreatureSound(this, kind, minDistance));
            }
        }

        public virtual bool PlayFootstepSound(float loudnessMultiplier) =>
            m_subsystemSoundMaterials.PlayFootstepSound(m_componentCreature, loudnessMultiplier);

        public override void Load(ValuesDictionary valuesDictionary, IdToEntityMap idToEntityMap) {
            m_subsystemTime = Project.FindSubsystem<SubsystemTime>(true);
            m_subsystemAudio = Project.FindSubsystem<SubsystemAudio>(true);
            m_subsystemSoundMaterials = Project.FindSubsystem<SubsystemSoundMaterials>(true);
            m_componentCreature = Entity.FindComponent<ComponentCreature>(true);
            m_idleSound = valuesDictionary.GetValue<string>("IdleSound");
            m_rareIdleSound = valuesDictionary.GetValue<string>("RareIdleSound");
            m_painSound = valuesDictionary.GetValue<string>("PainSound");
            m_moanSound = valuesDictionary.GetValue<string>("MoanSound");
            m_sneezeSound = valuesDictionary.GetValue<string>("SneezeSound");
            m_coughSound = valuesDictionary.GetValue<string>("CoughSound");
            m_pukeSound = valuesDictionary.GetValue<string>("PukeSound");
            m_attackSound = valuesDictionary.GetValue<string>("AttackSound");
            m_idleSoundMinDistance = valuesDictionary.GetValue<float>("IdleSoundMinDistance");
            m_rareIdleSoundMinDistance = valuesDictionary.GetValue<float>("RareIdleSoundMinDistance");
            m_rareIdleSoundProbability = valuesDictionary.GetValue<float>("RareIdleSoundProbability");
            m_painSoundMinDistance = valuesDictionary.GetValue<float>("PainSoundMinDistance");
            m_moanSoundMinDistance = valuesDictionary.GetValue<float>("MoanSoundMinDistance");
            m_sneezeSoundMinDistance = valuesDictionary.GetValue<float>("SneezeSoundMinDistance");
            m_coughSoundMinDistance = valuesDictionary.GetValue<float>("CoughSoundMinDistance");
            m_pukeSoundMinDistance = valuesDictionary.GetValue<float>("PukeSoundMinDistance");
            m_attackSoundMinDistance = valuesDictionary.GetValue<float>("AttackSoundMinDistance");
        }
    }
}


