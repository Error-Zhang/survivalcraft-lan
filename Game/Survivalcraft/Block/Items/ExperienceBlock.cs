using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("experience")]
    public class ExperienceBlock : Block {
        public Texture2D m_texture;

        public override void Initialize() {
            base.Initialize();
            m_texture = ContentManager.Get<Texture2D>("Textures/Experience");
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) { }
        public override int GetTextureSlotCount(long value) => 1;

        public override int GetFaceTextureSlot(int face, long value) => 0;

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            BlockRenderer.DrawFlatBlock(
                primitivesRenderer,
                value,
                size * 0.18f,
                ref matrix,
                m_texture,
                color,
                true,
                environmentData
            );
        }
    }
}