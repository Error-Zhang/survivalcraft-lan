namespace Game {
    internal sealed class CubePaint : IPaintableBlock {
        public int FallbackTextureSlot { get; set; } = -1;

        public int? GetPaintColor(long value) => PaintStateCodec.ReadColor(Terrain.ExtractData(value));

        public long Paint(SubsystemTerrain subsystemTerrain, long value, int? color) =>
            Terrain.ReplaceData(value, PaintStateCodec.WriteColor(Terrain.ExtractData(value), color));

        public IEnumerable<long> GetCreativeValues(int blockIndex) {
            long unpainted = Terrain.MakeBlockValue(blockIndex);
            yield return unpainted;
            for (int color = 0; color < 16; color++) {
                yield return Paint(null, unpainted, color);
            }
        }

        public bool AddDrops(BlockRegistrySnapshot registry, BlockDropTable table, Random random, long value, int color, List<BlockDropValue> drops) {
            long paintedValue = Paint(null, value, color);
            return table.AddStateDrops(registry, random, drops, Terrain.ExtractData(paintedValue), includeExperience: false);
        }
    }
}
