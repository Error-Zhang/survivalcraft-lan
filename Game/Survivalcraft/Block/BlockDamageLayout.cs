namespace Game {
    public readonly record struct BlockDamageLayout(int Shift, int Mask) {
        public static BlockDamageLayout Default { get; } = new(4, 0xFFF);

        public int Read(int value) => (Terrain.ExtractData(value) >> Shift) & Mask;

        public int Write(int value, int damage) {
            int data = Terrain.ExtractData(value);
            data = (data & ~(Mask << Shift)) | (Math.Clamp(damage, 0, Mask) << Shift);
            return Terrain.ReplaceData(value, data);
        }

        internal void ValidateDurability(int durability, string location) {
            if (durability < -1 || durability > Mask) {
                throw new InvalidDataException($"{location}: Tool.Durability {durability} must be between -1 and {Mask}.");
            }
        }
    }

    internal static class BlockDurability {
        public static int ApplyDamage(Block block, int value, int damageCount) {
            int durability = block.GetDurability(value);
            if (durability < 0) {
                return value;
            }
            int damage = block.GetDamage(value) + damageCount;
            return damage <= durability ? block.SetDamage(value, damage) : block.GetDamageDestructionValue(value);
        }

        public static float GetHealth(int durability, int damage) =>
            durability > 0 ? (durability - damage) / (float)durability : -1f;
    }
}
