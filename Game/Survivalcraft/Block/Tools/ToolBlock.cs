using Engine;
using Engine.Graphics;

namespace Game {
    public class ToolBlock(string modelName, int handleTextureSlot = -1, int headTextureSlot = -1) : Block, IBlockModelProvider {
        public BlockModelReference BlockModel => new(modelName, [HandleMesh, HeadMesh]);

        internal const string HandleMesh = "Handle";
        internal const string HeadMesh = "Head";

        BlockMesh m_standaloneBlockMesh = new();

        public override void Initialize() {
            base.Initialize();
            Model model = BlockModel.Load();
            BlockMesh mesh = new();
            AppendPart(HandleMesh, handleTextureSlot);
            AppendPart(HeadMesh, headTextureSlot);
            m_standaloneBlockMesh = mesh;

            void AppendPart(string name, int fallbackSlot) {
                ModelMesh part = model.FindMesh(name);
                Matrix transform = BlockMesh.GetBoneAbsoluteTransform(part.ParentBone) * Matrix.CreateTranslation(0f, -0.5f, 0f);
                BlockMesh partMesh = new();
                partMesh.AppendModelMeshPart(
                    part.MeshParts[0],
                    transform,
                    false,
                    false,
                    false,
                    false,
                    Color.White
                );
                partMesh.BindTextureTile(Textures.GetPartSlot(name, fallbackSlot));
                mesh.AppendBlockMesh(partMesh);
            }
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
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, 2f * size, ref matrix, environmentData);
            }
            else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, 2f * size, ref matrix, environmentData);
            }
        }
    }
}
