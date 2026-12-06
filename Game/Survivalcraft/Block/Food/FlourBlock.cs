using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("flour")]
    public class FlourBlock : FlatBlock {
        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            BlockRenderer.DrawFlatOrImageExtrusionBlock(
                primitivesRenderer,
                value,
                size,
                ref matrix,
                GetDefaultTexture(value),
                color * new Color(248, 255, 232),
                false,
                environmentData
            );
        }
    }
}