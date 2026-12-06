using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("snow")]
    public class SnowBlock : CubeBlock {
        const float m_height = 0.125f;

        public BoundingBox[] m_collisionBoxes = [new(new Vector3(0f, 0f, 0f), new Vector3(1f, m_height, 1f))];

        public override bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, long value) => face != 5;

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                m_height,
                m_height,
                m_height,
                m_height,
                Color.White,
                Color.White,
                Color.White,
                Color.White,
                Color.White,
                -1,
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
                    m_height,
                    ref matrix,
                    color,
                    color,
                    environmentData
                );
            }
            else {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
                    m_height,
                    ref matrix,
                    color,
                    color,
                    environmentData,
                    texture
                );
            }
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => m_collisionBoxes;
    }
}