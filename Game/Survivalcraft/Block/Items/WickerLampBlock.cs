namespace Game {
    [BlockId("wicker_lamp")]
    public class WickerLampBlock : AlphaTestCubeBlock {
        public override bool IsFurnitureEmissive(int value) => true;

        public override int GetFaceTextureSlot(int face, int value) {
            if (face != 5) {
                return DefaultTextureSlot;
            }
            return GetNamedFaceTextureSlot("Bottom");
        }
    }
}
