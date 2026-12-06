using Engine;
using Engine.Graphics;

namespace Game {
    public class PostedSignBlock : SignBlock, IElectricElementBlock, IPaintableBlock, IBlockModelProvider {
        const string SignMesh = "Sign";
        const string PostMesh = "Post";
        const string SurfaceMesh = "Surface";
        public BlockModelReference BlockModel => new(m_modelName, [SignMesh, PostMesh, SurfaceMesh]);

        public string m_modelName;

        public int m_coloredTextureSlot;

        int ColoredTextureSlot => Textures.GetVariantSlot("Painted", m_coloredTextureSlot);

        public int m_attachedSignBlockIndex;

        public BlockMesh m_standaloneBlockMesh = new();

        public BlockMesh m_standaloneColoredBlockMesh = new();

        public BlockMesh[] m_blockMeshes = new BlockMesh[16];

        public BlockMesh[] m_coloredBlockMeshes = new BlockMesh[16];

        public BlockMesh[] m_surfaceMeshes = new BlockMesh[16];

        public Vector3[] m_surfaceNormals = new Vector3[16];

        public BoundingBox[][] m_collisionBoxes = new BoundingBox[16][];

        public Vector3[] m_directions = new Vector3[16];

        protected PostedSignBlock(string modelName, int attachedSignBlockIndex) : this(modelName, -1, attachedSignBlockIndex) { }

        public PostedSignBlock(string modelName, int coloredTextureSlot, int attachedSignBlockIndex) {
            m_modelName = modelName;
            m_coloredTextureSlot = coloredTextureSlot;
            m_attachedSignBlockIndex = attachedSignBlockIndex;
        }

        public override void Initialize() {
            Model model = BlockModel.Load();
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(SignMesh).ParentBone);
            Matrix boneAbsoluteTransform2 = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(PostMesh).ParentBone);
            Matrix boneAbsoluteTransform3 = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh(SurfaceMesh).ParentBone);
            for (int i = 0; i < 16; i++) {
                bool hanging = GetHanging(i);
                Matrix m = Matrix.CreateRotationY(GetDirection(i) * (float)Math.PI / 4f) * Matrix.CreateTranslation(0.5f, 0f, 0.5f);
                if (hanging) {
                    m *= Matrix.CreateScale(1f, -1f, 1f) * Matrix.CreateTranslation(0f, 1f, 0f);
                }
                m_directions[i] = m.Forward;
                BlockMesh blockMesh = new();
                blockMesh.AppendModelMeshPart(
                    model.FindMesh(SignMesh).MeshParts[0],
                    boneAbsoluteTransform * m,
                    false,
                    hanging,
                    false,
                    false,
                    Color.White
                );
                BlockMesh blockMesh2 = new();
                blockMesh2.AppendModelMeshPart(
                    model.FindMesh(PostMesh).MeshParts[0],
                    boneAbsoluteTransform2 * m,
                    false,
                    hanging,
                    false,
                    false,
                    Color.White
                );
                m_blockMeshes[i] = new BlockMesh();
                m_blockMeshes[i].AppendBlockMesh(blockMesh);
                m_blockMeshes[i].AppendBlockMesh(blockMesh2);
                m_coloredBlockMeshes[i] = new BlockMesh();
                m_coloredBlockMeshes[i].AppendBlockMesh(m_blockMeshes[i]);
                m_blockMeshes[i]
                    .BindTextureTile(Textures.DefaultSlot);
                m_coloredBlockMeshes[i]
                    .BindTextureTile(ColoredTextureSlot);
                m_collisionBoxes[i] = new BoundingBox[2];
                m_collisionBoxes[i][0] = blockMesh.CalculateBoundingBox();
                m_collisionBoxes[i][1] = blockMesh2.CalculateBoundingBox();
                m_surfaceMeshes[i] = new BlockMesh();
                m_surfaceMeshes[i]
                    .AppendModelMeshPart(
                        model.FindMesh(SurfaceMesh).MeshParts[0],
                        boneAbsoluteTransform3 * m,
                        false,
                        hanging,
                        false,
                        false,
                        Color.White
                    );
                m_surfaceNormals[i] = -m.Forward;
                if (hanging) {
                    for (int j = 0; j < m_surfaceMeshes[i].Vertices.Count; j++) {
                        Vector2 textureCoordinates = m_surfaceMeshes[i].Vertices.Array[j].TextureCoordinates;
                        textureCoordinates.Y = 1f - textureCoordinates.Y;
                        m_surfaceMeshes[i].Vertices.Array[j].TextureCoordinates = textureCoordinates;
                    }
                }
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
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh(PostMesh).MeshParts[0],
                boneAbsoluteTransform2 * Matrix.CreateTranslation(0f, -0.6f, 0f),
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

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int? color = GetColor(Terrain.ExtractData(value));
            return SubsystemPalette.GetName(subsystemTerrain, color, base.GetDisplayName(subsystemTerrain, value));
        }

        public override string GetCategory(long value) {
            if (!GetColor(Terrain.ExtractData(value)).HasValue) {
                return base.GetCategory(value);
            }
            return "Painted";
        }

        public override IEnumerable<long> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetColor(0, null));
            int i = 0;
            while (i < 16) {
                yield return Terrain.MakeBlockValue(BlockIndex, 0, SetColor(0, i));
                int num = i + 1;
                i = num;
            }
        }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            int? color = GetColor(Terrain.ExtractData(oldValue));
            int data = SetColor(0, color);
            showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, data, BlockIndex);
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
            int data = Terrain.ExtractData(value);
            int variant = GetVariant(data);
            int? color = GetColor(data);
            Texture2D texture = GetDefaultTexture(value);
            TerrainGeometrySubset subsetOpaque = texture == null ? geometry.SubsetOpaque : geometry.GetGeometry(texture).SubsetOpaque;
            if (color.HasValue) {
                generator.GenerateMeshVertices(
                    this,
                    x,
                    y,
                    z,
                    m_coloredBlockMeshes[variant],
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
                    m_blockMeshes[variant],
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
                GetHanging(data) ? 5 : 4,
                0.01f,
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
            int? color2 = GetColor(Terrain.ExtractData(value));
            Texture2D texture = GetDefaultTexture(value);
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
            int variant = GetVariant(Terrain.ExtractData(value));
            return m_collisionBoxes[variant];
        }

        public override BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            TerrainRaycastResult raycastResult) {
            int? color = GetColor(Terrain.ExtractData(value));
            BlockPlacementData result;
            if (raycastResult.CellFace.Face < 4) {
                int data = AttachedSignBlock.SetFace(AttachedSignBlock.SetColor(0, color), raycastResult.CellFace.Face);
                result = default;
                result.Value = Terrain.MakeBlockValue(m_attachedSignBlockIndex, 0, data);
                result.CellFace = raycastResult.CellFace;
                return result;
            }
            Vector3 forward = Matrix.CreateFromQuaternion(componentMiner.ComponentCreature.ComponentCreatureModel.EyeRotation).Forward;
            float num = float.MinValue;
            int direction = 0;
            for (int i = 0; i < 8; i++) {
                float num2 = Vector3.Dot(forward, m_directions[i]);
                if (num2 > num) {
                    num = num2;
                    direction = i;
                }
            }
            int data2 = SetHanging(SetDirection(SetColor(0, color), direction), raycastResult.CellFace.Face == 5);
            result = default;
            result.Value = Terrain.MakeBlockValue(BlockIndex, 0, data2);
            result.CellFace = raycastResult.CellFace;
            return result;
        }

        public override BlockMesh GetSignSurfaceBlockMesh(int data) => m_surfaceMeshes[GetVariant(data)];

        public override Vector3 GetSignSurfaceNormal(int data) => m_surfaceNormals[GetVariant(data)];

        public ElectricElement CreateElectricElement(SubsystemElectricity subsystemElectricity, long value, int x, int y, int z) {
            int data = Terrain.ExtractData(value);
            return new SignElectricElement(subsystemElectricity, new CellFace(x, y, z, GetHanging(data) ? 5 : 4));
        }

        public ElectricConnectorType? GetConnectorType(SubsystemTerrain terrain,
            long value,
            int face,
            int connectorFace,
            int x,
            int y,
            int z) {
            if (GetHanging(Terrain.ExtractData(value))) {
                if (face != 5
                    || !SubsystemElectricity.GetConnectorDirection(face, 0, connectorFace).HasValue) {
                    return null;
                }
                return ElectricConnectorType.Input;
            }
            if (face != 4
                || !SubsystemElectricity.GetConnectorDirection(face, 0, connectorFace).HasValue) {
                return null;
            }
            return ElectricConnectorType.Input;
        }

        public int GetConnectionMask(long value) => int.MaxValue;

        public static int GetDirection(int data) => data & 7;

        public static int SetDirection(int data, int direction) => (data & -8) | (direction & 7);

        public static bool GetHanging(int data) => (data & 8) != 0;

        public static int SetHanging(int data, bool hanging) {
            if (!hanging) {
                return data & -9;
            }
            return data | 8;
        }

        public static int GetVariant(int data) => data & 0xF;

        public static int SetVariant(int data, int variant) => (data & -16) | (variant & 0xF);

        public static int? GetColor(int data) {
            if ((data & 0x10) != 0) {
                return (data >> 5) & 0xF;
            }
            return null;
        }

        public static int SetColor(int data, int? color) {
            if (color.HasValue) {
                return (data & -497) | 0x10 | ((color.Value & 0xF) << 5);
            }
            return data & -497;
        }
    }
}