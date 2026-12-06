using Engine;

namespace Game.Gameplay {
    internal readonly record struct MinerAttackTarget(ComponentBody Body, Vector3 Point, Vector3 Direction);

    internal static class MinerMeleeActions {
        internal static void Hit(ComponentMiner miner, MinerAttackTarget target, bool pokeAfter, float? hammerCharge) {
            var (componentBody, hitPoint, hitDirection) = target;
            Block block = miner.RuntimeServices.BlockRegistry.Blocks[Terrain.ExtractContents(miner.ActiveBlockValue)];
            float num; //伤害
            float num2; //玩家命中率
            float num3 = 1f; //生物命中率
            if (hammerCharge.HasValue) {
                int macheteIndex = miner.RuntimeServices.BlockRegistry.BuiltIn.IronMachete;
                long macheteValue = Terrain.MakeBlockValue(macheteIndex);
                float machetePower = miner.RuntimeServices.BlockRegistry.Blocks[macheteIndex].GetMeleePower(macheteValue);
                num = HammerChargeState.GetDamage(machetePower, hammerCharge.Value) * miner.AttackPower;
                num2 = HammerChargeState.GetHitChance(hammerCharge.Value);
            }
            else if (miner.ActiveBlockValue != 0) {
                num = block.GetMeleePower(miner.ActiveBlockValue) * miner.AttackPower * miner.m_random.Float(0.8f, 1.2f);
                num2 = block.GetMeleeHitProbability(miner.ActiveBlockValue);
            }
            else {
                num = miner.AttackPower * miner.m_random.Float(0.8f, 1.2f);
                num2 = 0.66f;
            }
            if (!hammerCharge.HasValue && componentBody.Velocity.Length() < 0.05f) {
                num2 *= 2f;
            }
            bool flag;
            ModsManager.HookAction(
                "OnMinerHit",
                modLoader => {
                    // ReSharper disable AccessToModifiedClosure
                    modLoader.OnMinerHit(
                        miner,
                        componentBody,
                        hitPoint,
                        hitDirection,
                        ref num,
                        ref num2,
                        ref num3,
                        out bool _
                    );
                    // ReSharper restore AccessToModifiedClosure
                    return false;
                }
            );
            if (miner.ComponentPlayer != null) {
                if (!hammerCharge.HasValue) {
                    miner.m_subsystemAudio.PlaySound("Audio/Swoosh", 1f, miner.m_random.Float(-0.2f, 0.2f), componentBody.Position, 3f, false);
                }
                flag = miner.m_random.Bool(hammerCharge.HasValue ? Math.Clamp(num2, 0f, HammerChargeState.MaxHitChance) : num2);
            }
            else {
                flag = miner.m_random.Bool(num3);
            }
            num *= miner.StrengthFactor;
            if (flag) {
                int durabilityReduction = 1;
                Attackment attackment = hammerCharge.HasValue
                    ? new HammerAttackment(componentBody, miner.Entity, hitPoint, hitDirection, num, hammerCharge.Value)
                    : new MeleeAttackment(componentBody, miner.Entity, hitPoint, hitDirection, num);
                ModsManager.HookAction(
                    "OnMinerHit2",
                    loader => {
                        loader.OnMinerHit2(miner, componentBody, hitPoint, hitDirection, ref durabilityReduction, ref attackment);
                        return false;
                    }
                );
                ComponentMiner.AttackBody(attackment);
                if (hammerCharge.HasValue) {
                    miner.m_subsystemAudio.PlayRandomSound("Audio/Impacts/Metal", 0.7f, -0.25f, hitPoint, 4f, false);
                }
                miner.DamageActiveTool(durabilityReduction);
            }
            else if (miner.ComponentCreature is ComponentPlayer) {
                HitValueParticleSystem particleSystem = new(
                    hitPoint + 0.75f * hitDirection,
                    1f * hitDirection + miner.ComponentCreature.ComponentBody.Velocity,
                    Color.White,
                    LanguageControl.Get(ComponentMiner.fName, 2)
                );
                if (miner.ComponentPlayer != null) {
                    particleSystem.AttackerPlayerIndex = miner.ComponentPlayer.PlayerData.PlayerIndex;
                }
                ModsManager.HookAction(
                    "SetHitValueParticleSystem",
                    modLoader => {
                        modLoader.SetHitValueParticleSystem(particleSystem, null);
                        return false;
                    }
                );
                miner.Project.FindSubsystem<SubsystemParticles>(true).AddParticleSystem(particleSystem);
            }
            if (miner.ComponentCreature.PlayerStats != null) {
                miner.ComponentCreature.PlayerStats.MeleeAttacks++;
                if (flag) {
                    miner.ComponentCreature.PlayerStats.MeleeHits++;
                }
            }
            if (pokeAfter) {
                miner.Poke(false);
            }
        }
    }
}
