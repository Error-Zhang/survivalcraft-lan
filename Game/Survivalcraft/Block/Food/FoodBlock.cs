using Engine;
using Engine.Graphics;

namespace Game {
    public class FoodBlock : Block, IBlockModelProvider {
        public BlockModelReference BlockModel => new(m_modelName, []);

        public BlockMesh m_standaloneBlockMesh = new();

        public string m_modelName;

        public Matrix m_tcTransform;

        public Color m_color;

        public long m_rottenValue;

        protected FoodBlock(string modelName, Color color, long rottenValue) : this(modelName, Matrix.Identity, color, rottenValue) { }

        public FoodBlock(string modelName, Matrix tcTransform, Color color, long rottenValue) {
            m_modelName = modelName;
            m_tcTransform = tcTransform;
            m_color = color;
            m_rottenValue = rottenValue;
        }

        public override void Initialize() {
            Model model = BlockModel.Load();
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.Meshes[0].ParentBone);
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.Meshes[0].MeshParts[0],
                boneAbsoluteTransform,
                false,
                false,
                false,
                false,
                m_color
            );
            m_standaloneBlockMesh.TransformTextureCoordinates(m_tcTransform);
            if (Textures.TryGetPartSlot("Body", out int textureSlot)) {
                m_standaloneBlockMesh.BindBakedTextureTile(textureSlot);
            }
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
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, 2f * size, ref matrix, environmentData);
            } else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, 2f * size, ref matrix, environmentData);
            }
        }

        public override long GetDamageDestructionValue(long value) => m_rottenValue;
    }
}