using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("shadow")]
    public class ShadowBlock : Block {
        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) { }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) { }

        public override int GetShadowStrength(long value) => Terrain.ExtractData(value) - 128;

        public static int SetShadowStrength(int data, int shadowStrength) {
            shadowStrength = Math.Clamp(shadowStrength, -128, 128);
            return shadowStrength + 128;
        }
    }
}