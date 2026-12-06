namespace Game {
    [BlockId("large_dry_bush")]
    public class LargeDryBushBlock : CrossBlock {
        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            dropValues.Add(new BlockDropValue { Value = BuiltInBlocks.Stick, Count = 1 });
            showDebris = true;
        }
    }
}