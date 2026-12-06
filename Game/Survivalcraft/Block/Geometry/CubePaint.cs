namespace Game {
    internal sealed class CubePaint : IPaintableBlock {
        public int FallbackTextureSlot { get; set; } = -1;

        public int? GetPaintColor(int value) => PaintStateCodec.ReadColor(Terrain.ExtractData(value));

        public int Paint(SubsystemTerrain subsystemTerrain, int value, int? color) =>
            Terrain.ReplaceData(value, PaintStateCodec.WriteColor(Terrain.ExtractData(value), color));

        public IEnumerable<int> GetCreativeValues(int blockIndex) {
            int unpainted = Terrain.MakeBlockValue(blockIndex);
            yield return unpainted;
            for (int color = 0; color < 16; color++) {
                yield return Paint(null, unpainted, color);
            }
        }

        public bool AddDrops(BlockRegistrySnapshot registry, BlockDropTable table, Random random, int value, int color, List<BlockDropValue> drops) {
            int paintedValue = Paint(null, value, color);
            return table.AddStateDrops(registry, random, drops, Terrain.ExtractData(paintedValue), includeExperience: false);
        }
    }
}
