namespace Game {
    [SubsystemTemplate("InWaterBlockBehavior")]
    public class SubsystemInWaterBlockBehavior : SubsystemWaterBlockBehavior {
        public override void OnItemHarvested(int x, int y, int z, long blockValue, ref BlockDropValue dropValue, ref long newBlockValue) {
            int level = FluidBlock.GetLevel(Terrain.ExtractData(blockValue));
            newBlockValue = Terrain.MakeBlockValue(Registry.BuiltIn.Water, 0, FluidBlock.SetLevel(0, level));
            dropValue.Value = Terrain.MakeBlockValue(Terrain.ExtractContents(blockValue));
            dropValue.Count = 1;
        }
    }
}
