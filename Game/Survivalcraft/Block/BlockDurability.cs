using GameEntitySystem;

namespace Game {
    public static class BlockDurability {
        public static long DamageItem(long value, int damageCount, Entity owner = null) {
            Block block = BlockRegistry.Current.Blocks[Terrain.ExtractContents(value)];
            long result = 0;
            bool skipVanilla = false;
            ModsManager.HookAction(
                "DamageItem",
                modLoader => {
                    result = modLoader.DamageItem(block, value, damageCount, owner, out skipVanilla);
                    return false;
                }
            );
            if (skipVanilla) {
                return result;
            }
            return ApplyDamage(block, value, damageCount);
        }

        internal static long ApplyDamage(Block block, long value, int damageCount) {
            int durability = block.GetDurability(value);
            if (durability < 0) {
                return value;
            }
            int damage = block.GetDamage(value) + damageCount;
            return damage <= durability ? block.SetDamage(value, damage) : block.GetDamageDestructionValue(value);
        }

        internal static float GetHealth(int durability, int damage) =>
            durability > 0 ? (durability - damage) / (float)durability : -1f;
    }
}
