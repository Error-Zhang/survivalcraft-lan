namespace Game {
    internal sealed class CubePaint : IPaintableBlock {
        readonly int m_stateVersion;

        public CubePaint(int stateVersion) {
            if (stateVersion is not (1 or 2)) {
                throw new InvalidDataException($"Unsupported PaintStateVersion {stateVersion}. Expected 1 or 2.");
            }
            m_stateVersion = stateVersion;
        }

        public int FallbackTextureSlot { get; set; } = -1;

        public BlockDamageLayout DamageLayout => m_stateVersion == 2 ? new(5, 0x7FF) : BlockDamageLayout.Default;

        public int? GetPaintColor(int value) => PaintStateCodec.ReadColor(Terrain.ExtractData(value));

        public int Paint(SubsystemTerrain subsystemTerrain, int value, int? color) =>
            Terrain.ReplaceData(value, PaintStateCodec.WriteColor(Terrain.ExtractData(value), color, m_stateVersion));

        public IEnumerable<int> GetCreativeValues(int blockIndex) {
            int unpainted = Terrain.MakeBlockValue(blockIndex);
            yield return unpainted;
            for (int color = 0; color < 16; color++) {
                yield return Paint(null, unpainted, color);
            }
        }

        public bool AddDrops(BlockDropTable table, Random random, int value, int color, List<BlockDropValue> drops) {
            int paintedValue = Paint(null, value, color);
            return table.AddStateDrops(random, drops, Terrain.ExtractData(paintedValue), includeExperience: false);
        }
    }
}
