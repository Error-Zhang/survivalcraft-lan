using Engine;
using Engine.Graphics;

namespace Game {
    public class GunpowderKegBlock : Block, IElectricElementBlock, IBlockModelProvider {
        const string KegMesh = "Keg";
        const string FuseMesh = "Fuse";
        public BlockModelReference BlockModel => new(m_modelName, [KegMesh, FuseMesh]);

        public BlockMesh m_standaloneBlockMesh = new();

        public BlockMesh m_blockMesh = new();

        public BoundingBox[] m_collisionBoxes;

        public string m_modelName;

        public bool m_isIncendiary;

        public Vector3 FuseOffset { get; set; }

        public GunpowderKegBlock(string modelName, bool isIncendiary) {
            m_modelName = modelName;
            m_isIncendiary = isIncendiary;
        }

        public override void Initialize() {
            Model model = BlockModel.Load();
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(KegMesh).ParentBone);
            FuseOffset = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(FuseMesh).ParentBone).Translation + new Vector3(0.5f, 0f, 0.5f);
            BlockMesh blockMesh = new();
            blockMesh.AppendModelMeshPart(
                model.FindMesh(KegMesh).MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateTranslation(0.5f, 0f, 0.5f),
                false,
                false,
                false,
                false,
                Color.White
            );
            m_blockMesh.AppendBlockMesh(blockMesh);
            m_blockMesh.BindTextureTile(Textures.GetPartSlot("Body", m_isIncendiary ? 57 : 61), sourceSlot: 61);
            m_collisionBoxes = [blockMesh.CalculateBoundingBox()];
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh(KegMesh).MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateTranslation(0f, -0.5f, 0f),
                false,
                false,
                false,
                false,
                Color.White
            );
            m_standaloneBlockMesh.BindTextureTile(Textures.GetPartSlot("Body", m_isIncendiary ? 57 : 61), sourceSlot: 61);
            base.Initialize();
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            TerrainGeometrySubset subsetOpaque = texture == null ? geometry.SubsetOpaque : geometry.GetGeometry(texture).SubsetOpaque;
            generator.GenerateMeshVertices(
                this,
                x,
                y,
                z,
                m_blockMesh,
                Color.White,
                null,
                subsetOpaque
            );
            generator.GenerateWireVertices(
                value,
                x,
                y,
                z,
                4,
                0.25f,
                Vector2.Zero,
                subsetOpaque
            );
        }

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
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, size, ref matrix, environmentData);
            }
            else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, size, ref matrix, environmentData);
            }
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => m_collisionBoxes;

        public ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z) =>
            new GunpowderKegElectricElement(subsystemElectricity, new CellFace(x, y, z, 4));

        public ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z) {
            if (face == 4) {
                return ElectricConnectorType.Input;
            }
            return null;
        }

        public int GetConnectionMask(long value) => int.MaxValue;
    }
}