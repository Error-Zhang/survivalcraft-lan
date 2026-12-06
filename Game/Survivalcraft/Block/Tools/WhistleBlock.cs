using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("whistle")]
    public class WhistleBlock : Block {
        public BlockMesh m_standaloneBlockMesh = new();

        public override void Initialize() {
            Model model = ContentManager.Get<Model>("Models/Whistle");
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Whistle").ParentBone);
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh("Whistle").MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateTranslation(0f, -0.04f, 0f),
                false,
                false,
                false,
                false,
                new Color(255, 255, 255)
            );
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh("Whistle").MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateTranslation(0f, -0.04f, 0f),
                false,
                true,
                false,
                false,
                new Color(64, 64, 64)
            );
            base.Initialize();
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) { }

        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) =>
            BlockDrawDemand.FromBlockMesh(TexturedBatchKey.MeshAlphaTest, m_standaloneBlockMesh);

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, 9f * size, ref matrix, environmentData);
            } else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, 9f * size, ref matrix, environmentData);
            }
        }
    }
}