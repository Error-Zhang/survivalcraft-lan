using Engine;
using Engine.Graphics;

namespace Game {
    public class FlatBlock : Block {
        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) { }

        /// <summary>交叉面片家族：上界 2 quad（billboard 单 quad，无指向时两面）。</summary>
        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) => BlockDrawDemand.Flat;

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
                color,
                false,
                environmentData
            );
        }
    }
}