using Engine;
using Engine.Graphics;

namespace Game {
    public class AttachedSignBlock : SignBlock, IElectricElementBlock, IPaintableBlock, IBlockModelProvider, IPistonMovable {
        const string SignMesh = "Sign";
        const string SurfaceMesh = "Surface";
        public BlockModelReference BlockModel => new(m_modelName, [SignMesh, SurfaceMesh]);

        public string m_modelName;

        public int m_coloredTextureSlot;

        int ColoredTextureSlot => Textures.GetVariantSlot("Painted", m_coloredTextureSlot);

        public int m_postedSignBlockIndex;

        public BlockMesh m_standaloneBlockMesh = new();

        public BlockMesh m_standaloneColoredBlockMesh = new();

        public BlockMesh[] m_blockMeshes = new BlockMesh[4];

        public BlockMesh[] m_coloredBlockMeshes = new BlockMesh[4];

        public BlockMesh[] m_surfaceMeshes = new BlockMesh[4];

        public Vector3[] m_surfaceNormals = new Vector3[4];

        public BoundingBox[][] m_collisionBoxes = new BoundingBox[4][];

        protected AttachedSignBlock(string modelName, int postedSignBlockIndex) : this(modelName, -1, postedSignBlockIndex) { }

        public AttachedSignBlock(string modelName, int coloredTextureSlot, int postedSignBlockIndex) {
            m_modelName = modelName;
            m_coloredTextureSlot = coloredTextureSlot;
            m_postedSignBlockIndex = postedSignBlockIndex;
        }

        public override void Initialize() {
            Model model = BlockModel.Load();
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(SignMesh).ParentBone);
            Matrix boneAbsoluteTransform2 = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(SurfaceMesh).ParentBone);
            for (int i = 0; i < 4; i++) {
                float radians = (float)Math.PI / 2f * i;
                Matrix m = Matrix.CreateTranslation(0f, 0f, -15f / 32f)
                    * Matrix.CreateRotationY(radians)
                    * Matrix.CreateTranslation(0.5f, -0.3125f, 0.5f);
                BlockMesh blockMesh = new();
                blockMesh.AppendModelMeshPart(
                    model.FindMesh(SignMesh).MeshParts[0],
                    boneAbsoluteTransform * m,
                    false,
                    false,
                    false,
                    false,
                    Color.White
                );
                m_blockMeshes[i] = new BlockMesh();
                m_blockMeshes[i].AppendBlockMesh(blockMesh);
                m_coloredBlockMeshes[i] = new BlockMesh();
                m_coloredBlockMeshes[i].AppendBlockMesh(m_blockMeshes[i]);
                m_blockMeshes[i]
                    .BindTextureTile(Textures.DefaultSlot);
                m_coloredBlockMeshes[i]
                    .BindTextureTile(ColoredTextureSlot);
                m_collisionBoxes[i] = new BoundingBox[1];
                m_collisionBoxes[i][0] = blockMesh.CalculateBoundingBox();
                m_surfaceMeshes[i] = new BlockMesh();
                m_surfaceMeshes[i]
                .AppendModelMeshPart(
                    model.FindMesh(SurfaceMesh).MeshParts[0],
                    boneAbsoluteTransform2 * m,
                    false,
                    false,
                    false,
                    false,
                    Color.White
                );
                m_surfaceNormals[i] = -m.Forward;
            }
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh(SignMesh).MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateTranslation(0f, -0.6f, 0f),
                false,
                false,
                false,
                false,
                Color.White
            );
            m_standaloneColoredBlockMesh.AppendBlockMesh(m_standaloneBlockMesh);
            m_standaloneBlockMesh.BindTextureTile(Textures.DefaultSlot);
            m_standaloneColoredBlockMesh.BindTextureTile(ColoredTextureSlot);
            base.Initialize();
        }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            int? color = GetColor(Terrain.ExtractData(oldValue));
            int data = PostedSignBlock.SetColor(0, color);
            showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, data, m_postedSignBlockIndex);
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) {
            int? color = GetColor(Terrain.ExtractData(value));
            if (color.HasValue) {
                return new BlockDebrisParticleSystem(
                    subsystemTerrain,
                    position,
                    strength,
                    Properties.Appearance.DestructionDebrisScale,
                    SubsystemPalette.GetColor(subsystemTerrain, color),
                    ColoredTextureSlot
                );
            }
            return new BlockDebrisParticleSystem(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, Color.White, Textures.DefaultSlot);
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            TerrainGeometrySubset subsetOpaque = texture == null ? geometry.SubsetOpaque : geometry.GetGeometry(texture).SubsetOpaque;
            int data = Terrain.ExtractData(value);
            int face = GetFace(data);
            int? color = GetColor(data);
            if (color.HasValue) {
                generator.GenerateMeshVertices(
                    this,
                    x,
                    y,
                    z,
                    m_coloredBlockMeshes[face],
                    SubsystemPalette.GetColor(generator, color),
                    null,
                    subsetOpaque
                );
            }
            else {
                generator.GenerateMeshVertices(
                    this,
                    x,
                    y,
                    z,
                    m_blockMeshes[face],
                    Color.White,
                    null,
                    subsetOpaque
                );
            }
            generator.GenerateWireVertices(
                value,
                x,
                y,
                z,
                GetFace(data),
                0.375f,
                Vector2.Zero,
                subsetOpaque
            );
        }

        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) =>
            BlockDrawDemand.FromBlockMesh(TexturedBatchKey.MeshAlphaTest, GetColor(Terrain.ExtractData(value)).HasValue ? m_standaloneColoredBlockMesh : m_standaloneBlockMesh);

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            Texture2D texture = GetDefaultTexture(value);
            int? color2 = GetColor(Terrain.ExtractData(value));
            if (color2.HasValue) {
                if (texture == null) {
                    BlockRenderer.DrawMeshBlock(
                        primitivesRenderer,
                        m_standaloneColoredBlockMesh,
                        color * SubsystemPalette.GetColor(environmentData, color2),
                        1.25f * size,
                        ref matrix,
                        environmentData
                    );
                }
                else {
                    BlockRenderer.DrawMeshBlock(
                        primitivesRenderer,
                        m_standaloneColoredBlockMesh,
                        texture,
                        color * SubsystemPalette.GetColor(environmentData, color2),
                        1.25f * size,
                        ref matrix,
                        environmentData
                    );
                }
            }
            else {
                if (texture == null) {
                    BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, 1.25f * size, ref matrix, environmentData);
                }
                else {
                    BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, 1.25f * size, ref matrix, environmentData);
                }
            }
        }

        public int? GetPaintColor(long value) => GetColor(Terrain.ExtractData(value));

        public long Paint(SubsystemTerrain terrain, long value, int? color) {
            int data = Terrain.ExtractData(value);
            return Terrain.ReplaceData(value, SetColor(data, color));
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) {
            int face = GetFace(Terrain.ExtractData(value));
            return m_collisionBoxes[face];
        }

        public override BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            TerrainRaycastResult raycastResult) => default;

        public override BlockMesh GetSignSurfaceBlockMesh(int data) => m_surfaceMeshes[GetFace(data)];

        public override Vector3 GetSignSurfaceNormal(int data) => m_surfaceNormals[GetFace(data)];

        public ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z) {
            int data = Terrain.ExtractData(value);
            return new SignElectricElement(subsystemElectricity, new CellFace(x, y, z, GetFace(data)));
        }

        public ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z) {
            int data = Terrain.ExtractData(value);
            if (face != GetFace(data)
                || !SubsystemElectricity.GetConnectorDirection(face, 0, connectorFace).HasValue) {
                return null;
            }
            return ElectricConnectorType.Input;
        }

        public int GetConnectionMask(long value) => int.MaxValue;

        public static int GetFace(int data) => data & 3;

        public static int SetFace(int data, int face) => (data & -4) | (face & 3);

        public static int? GetColor(int data) {
            if ((data & 4) != 0) {
                return (data >> 3) & 0xF;
            }
            return null;
        }

        public static int SetColor(int data, int? color) {
            if (color.HasValue) {
                return (data & -125) | 4 | ((color.Value & 0xF) << 3);
            }
            return data & -125;
        }

        public virtual bool IsMovableByPiston(long value, int pistonFace, int y, out bool isEnd) {
            isEnd = true;
            int data = Terrain.ExtractData(value);
            return pistonFace == GetFace(data);
        }
    }
}