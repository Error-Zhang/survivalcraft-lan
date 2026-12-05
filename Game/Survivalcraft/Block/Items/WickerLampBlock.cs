namespace Game {
    [BlockId("wicker_lamp")]
    public class WickerLampBlock : AlphaTestCubeBlock, IFurnitureAppearance {
        public bool IsFurnitureEmissive(int value) => true;

        public override int GetFaceTextureSlot(int face, int value) {
            if (face != 5) {
                return Textures.DefaultSlot;
            }
            return Textures.GetNamedFaceSlot("Bottom");
        }
    }
}
