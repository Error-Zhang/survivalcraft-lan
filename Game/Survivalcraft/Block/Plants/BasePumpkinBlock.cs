using Engine;
using Engine.Graphics;
using Survivalcraft.Simulation.Food;

namespace Game {
    public abstract class BasePumpkinBlock : Block, IFoodDefinitionProvider {
        public BlockMesh[] m_blockMeshesBySize = new BlockMesh[8];

        public BlockMesh[] m_standaloneBlockMeshesBySize = new BlockMesh[8];

        public BoundingBox[][] m_collisionBoxesBySize = new BoundingBox[8][];

        public bool m_isRotten;

        public BasePumpkinBlock(bool isRotten) => m_isRotten = isRotten;

        public override void Initialize() {
            Model model = ContentManager.Get<Model>("Models/Pumpkins");
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Pumpkin").ParentBone);
            for (int i = 0; i < 8; i++) {
                float num = MathUtils.Lerp(0.2f, 1f, i / 7f);
                float num2 = MathF.Min(0.3f * num, 0.7f * (1f - num));
                Color color;
                if (m_isRotten) {
                    color = Color.White;
                }
                else {
                    color = Color.Lerp(new Color(0, 128, 128), new Color(80, 255, 255), i / 7f);
                    if (i == 7) {
                        color.R = byte.MaxValue;
                    }
                }
                m_blockMeshesBySize[i] = new BlockMesh();
                if (i >= 1) {
                    m_blockMeshesBySize[i]
                        .AppendModelMeshPart(
                            model.FindMesh("Pumpkin").MeshParts[0],
                            boneAbsoluteTransform * Matrix.CreateScale(num) * Matrix.CreateTranslation(0.5f + num2, 0f, 0.5f + num2),
                            false,
                            false,
                            false,
                            false,
                            color
                        );
                }
                m_blockMeshesBySize[i].BindTextureTile(Textures.GetPartSlot("Body", m_isRotten ? 160 : 102), sourceSlot: 102);
                m_standaloneBlockMeshesBySize[i] = new BlockMesh();
                m_standaloneBlockMeshesBySize[i]
                    .AppendModelMeshPart(
                        model.FindMesh("Pumpkin").MeshParts[0],
                        boneAbsoluteTransform * Matrix.CreateScale(num) * Matrix.CreateTranslation(0f, -0.23f, 0f),
                        false,
                        false,
                        false,
                        false,
                        color
                    );
                m_standaloneBlockMeshesBySize[i].BindTextureTile(Textures.GetPartSlot("Body", m_isRotten ? 160 : 102), sourceSlot: 102);
            }
            for (int j = 0; j < 8; j++) {
                BoundingBox boundingBox = m_blockMeshesBySize[j].Vertices.Count > 0
                    ? m_blockMeshesBySize[j].CalculateBoundingBox()
                    : new BoundingBox(new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f));
                float num3 = boundingBox.Max.X - boundingBox.Min.X;
                if (num3 < 0.8f) {
                    float num4 = (0.8f - num3) / 2f;
                    boundingBox.Min.X -= num4;
                    boundingBox.Min.Z -= num4;
                    boundingBox.Max.X += num4;
                    boundingBox.Max.Y = 0.4f;
                    boundingBox.Max.Z += num4;
                }
                m_collisionBoxesBySize[j] = [boundingBox];
            }
            base.Initialize();
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) {
            int size = GetSize(Terrain.ExtractData(value));
            return m_collisionBoxesBySize[size];
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            TerrainGeometrySubset subsetOpaque = texture == null ? geometry.SubsetOpaque : geometry.GetGeometry(texture).SubsetOpaque;
            TerrainGeometrySubset subsetAlphaTest = texture == null ? geometry.SubsetAlphaTest : geometry.GetGeometry(texture).SubsetAlphaTest;
            int data = Terrain.ExtractData(value);
            int size = GetSize(data);
            bool isDead = GetIsDead(data);
            if (size >= 1) {
                generator.GenerateMeshVertices(
                    this,
                    x,
                    y,
                    z,
                    m_blockMeshesBySize[size],
                    Color.White,
                    null,
                    subsetOpaque
                );
            }
            if (size == 0) {
                generator.GenerateCrossfaceVertices(
                    this,
                    value,
                    x,
                    y,
                    z,
                    new Color(160, 160, 160),
                    11,
                    subsetAlphaTest
                );
            }
            else if (size < 7
                && !isDead) {
                generator.GenerateCrossfaceVertices(
                    this,
                    value,
                    x,
                    y,
                    z,
                    Color.White,
                    28,
                    subsetAlphaTest
                );
            }
        }

        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) =>
            BlockDrawDemand.FromBlockMesh(TexturedBatchKey.MeshAlphaTest, m_standaloneBlockMeshesBySize[GetSize(Terrain.ExtractData(value))]);

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int size2 = GetSize(Terrain.ExtractData(value));
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMeshesBySize[size2], color, 2f * size, ref matrix, environmentData);
            }
            else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMeshesBySize[size2], texture, color, 2f * size, ref matrix, environmentData);
            }
        }

        public override int GetShadowStrength(long value) => GetSize(Terrain.ExtractData(value));

        public FoodDefinition GetFoodDefinition(long value) {
            int data = Terrain.ExtractData(value);
            FoodDefinition food = FoodDefinitionProvider.FromSettings(ResourceId ?? $"{GetType().Name}:{BlockIndex}", Properties.Food);
            if (GetSize(data) != 7) {
                food.Values.Energy = 0f;
                food.Values.Satiety = 0f;
                food.Values.Nutrition = 0f;
            }
            if (!GetIsDead(data)) {
                food.Values.SpoilRate = 0f;
            }
            return food;
        }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            showDebris = true;
            int size = GetSize(Terrain.ExtractData(oldValue));
            if (size >= 1) {
                long value = SetDamage(Terrain.MakeBlockValue(BlockIndex, 0, SetSize(SetIsDead(0, true), size)), GetDamage(oldValue));
                showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, Terrain.ExtractData(value), BlockIndex);
            }
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) {
            int size = GetSize(Terrain.ExtractData(value));
            float num = MathUtils.Lerp(0.2f, 1f, size / 7f);
            Color color = size == 7 ? Color.White : new Color(0, 128, 128);
            return new BlockDebrisParticleSystem(
                subsystemTerrain,
                position,
                1.5f * strength,
                Properties.Appearance.DestructionDebrisScale * num,
                color,
                Textures.DefaultSlot
            );
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            string str = "BasePumpkinBlock";
            int size = GetSize(Terrain.ExtractData(value));
            if (m_isRotten) {
                if (size >= 7) {
                    return string.Format(LanguageControl.Get(str, "2"), LanguageControl.Get(str, "4"));
                }
                return string.Format(LanguageControl.Get(str, "3"), LanguageControl.Get(str, "4"), LanguageControl.Get(str, "5"));
            }
            if (size >= 7) {
                return LanguageControl.Get(str, "1");
            }
            return string.Format(LanguageControl.Get(str, "2"), LanguageControl.Get(str, "5"));
        }

        public override IEnumerable<long> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetSize(SetIsDead(0, true), 1));
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetSize(SetIsDead(0, true), 3));
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetSize(SetIsDead(0, true), 5));
            yield return Terrain.MakeBlockValue(BlockIndex, 0, SetSize(SetIsDead(0, true), 7));
        }

        public static int GetSize(int data) => 7 - (data & 7);

        public static int SetSize(int data, int size) => (data & -8) | (7 - (size & 7));

        public static bool GetIsDead(int data) => (data & 8) != 0;

        public static int SetIsDead(int data, bool isDead) {
            if (!isDead) {
                return data & -9;
            }
            return data | 8;
        }

        protected override BlockDamageLayout DamageLayout => new(4, 1);

        public override long GetDamageDestructionValue(long value) {
            if (m_isRotten) {
                return 0;
            }
            int data = Terrain.ExtractData(value);
            return SetDamage(Terrain.MakeBlockValue(BuiltInBlocks.RottenPumpkin, 0, data), 0);
        }

    }
}
