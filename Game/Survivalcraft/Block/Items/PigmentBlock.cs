using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("pigment")]
    public class PigmentBlock : FlatBlock {
        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int value2 = Terrain.ExtractData(value);
            BlockRenderer.DrawFlatOrImageExtrusionBlock(
                primitivesRenderer,
                value,
                size,
                ref matrix,
                GetDefaultTexture(value),
                color * SubsystemPalette.GetColor(environmentData, value2),
                false,
                environmentData
            );
        }
    }
}