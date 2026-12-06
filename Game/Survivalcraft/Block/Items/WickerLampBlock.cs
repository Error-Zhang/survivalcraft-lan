namespace Game {
    [BlockId("wicker_lamp")]
    public class WickerLampBlock : AlphaTestCubeBlock, IFurnitureAppearance {
        public bool IsFurnitureEmissive(long value) => true;

        public override int GetFaceTextureSlot(int face, long value) {
            if (face != 5) {
                return Textures.DefaultSlot;
            }
            return Textures.GetNamedFaceSlot("Bottom");
        }
    }
}
