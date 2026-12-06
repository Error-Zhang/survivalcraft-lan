namespace Game {
    public readonly record struct BlockDamageLayout(int Shift, int Mask) {
        public static BlockDamageLayout Default { get; } = new(4, 0xFFF);

        public int Read(long value) => (Terrain.ExtractData(value) >> Shift) & Mask;

        public long Write(long value, int damage) {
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
}
