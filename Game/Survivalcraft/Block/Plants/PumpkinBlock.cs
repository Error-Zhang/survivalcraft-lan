namespace Game {
    [BlockId("pumpkin")]
    public class PumpkinBlock : BasePumpkinBlock, IPistonMovable {
        public PumpkinBlock() : base(false) { }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            base.GetDropValues(subsystemTerrain, oldValue, newValue, toolLevel, dropValues, out showDebris);
            int data = Terrain.ExtractData(oldValue);
            if (GetSize(data) == 7
                && !GetIsDead(data)
                && Random.Bool(0.5f)) {
                dropValues.Add(new BlockDropValue { Value = BuiltInBlocks.Experience, Count = 1 });
            }
        }

        public virtual bool IsMovableByPiston(long value, int pistonFace, int y, out bool isEnd) {
            isEnd = false;
            return false;
        }
    }
}