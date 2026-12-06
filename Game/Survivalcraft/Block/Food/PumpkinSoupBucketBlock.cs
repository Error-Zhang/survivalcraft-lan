using System.Globalization;
using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("pumpkin_soup_bucket")]
    public class PumpkinSoupBucketBlock : BucketBlock, IProceduralCraftingRecipeProvider {
        public BlockMesh m_standaloneBlockMesh = new();

        public const string fName = "PumpkinSoupBucketBlock";

        public override void Initialize() {
            Model model = ContentManager.Get<Model>("Models/FullBucket");
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Bucket").ParentBone);
            Matrix boneAbsoluteTransform2 = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Contents").ParentBone);
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh("Contents").MeshParts[0],
                boneAbsoluteTransform2 * Matrix.CreateRotationY(MathUtils.DegToRad(180f)) * Matrix.CreateTranslation(0f, -0.3f, 0f),
                false,
                false,
                false,
                false,
                new Color(200, 130, 35)
            );
            m_standaloneBlockMesh.BindTextureTile(Textures.GetPartSlot("Contents"));
            m_standaloneBlockMesh.AppendModelMeshPart(
                model.FindMesh("Bucket").MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateRotationY(MathUtils.DegToRad(180f)) * Matrix.CreateTranslation(0f, -0.3f, 0f),
                false,
                false,
                false,
                false,
                Color.White
            );
            base.Initialize();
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
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, color, 2f * size, ref matrix, environmentData);
            } else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBlockMesh, texture, color, 2f * size, ref matrix, environmentData);
            }
        }

        public override long GetDamageDestructionValue(long value) => BuiltInBlocks.RottenPumpkinSoupBucket;

        public virtual IEnumerable<CraftingRecipe> GetProceduralCraftingRecipes() {
            int isDead = 0;
            while (isDead <= 1) {
                int num;
                for (int rot = 0; rot <= 1; rot = num) {
                    CraftingRecipe craftingRecipe = new() {
                        ResultCount = 1,
                        ResultValue = BuiltInBlocks.PumpkinSoupBucket,
                        RequiredHeatLevel = 1f,
                        Description = LanguageControl.Get(fName, "1")
                    };
                    int data = BasePumpkinBlock.SetIsDead(BasePumpkinBlock.SetSize(0, 7), isDead != 0);
                    long value = SetDamage(Terrain.MakeBlockValue(BuiltInBlocks.Pumpkin, 0, data), rot);
                    craftingRecipe.Ingredients[0] = $"pumpkin:{Terrain.ExtractData(value).ToString(CultureInfo.InvariantCulture)}";
                    craftingRecipe.Ingredients[1] = "waterbucket";
                    yield return craftingRecipe;
                    num = rot + 1;
                }
                num = isDead + 1;
                isDead = num;
            }
        }
    }
}