using System.Globalization;
using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("paint_bucket")]
    public class PaintBucketBlock : BucketBlock, IProceduralCraftingRecipeProvider {
        public BlockMesh m_standaloneBucketBlockMesh = new();

        public BlockMesh m_standalonePaintBlockMesh = new();

        public const string fName = "PaintBucketBlock";

        public override void Initialize() {
            Model model = ContentManager.Get<Model>("Models/FullBucket");
            Matrix boneAbsoluteTransform = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Bucket").ParentBone);
            Matrix boneAbsoluteTransform2 = BlockMesh.GetBoneAbsoluteTransform(model.FindMesh("Contents").ParentBone);
            m_standaloneBucketBlockMesh.AppendModelMeshPart(
                model.FindMesh("Bucket").MeshParts[0],
                boneAbsoluteTransform * Matrix.CreateRotationY(MathUtils.DegToRad(180f)) * Matrix.CreateTranslation(0f, -0.3f, 0f),
                false,
                false,
                false,
                false,
                Color.White
            );
            m_standalonePaintBlockMesh.AppendModelMeshPart(
                model.FindMesh("Contents").MeshParts[0],
                boneAbsoluteTransform2 * Matrix.CreateRotationY(MathUtils.DegToRad(180f)) * Matrix.CreateTranslation(0f, -0.3f, 0f),
                false,
                false,
                false,
                false,
                Color.White
            );
            m_standalonePaintBlockMesh.BindTextureTile(Textures.GetPartSlot("Contents"));
            base.Initialize();
        }

        public override BlockDrawDemand GetDrawDemand(long value, SubsystemTerrain subsystemTerrain) =>
            BlockDrawDemand.Sum(
                BlockDrawDemand.FromBlockMesh(TexturedBatchKey.MeshAlphaTest, m_standaloneBucketBlockMesh),
                BlockDrawDemand.FromBlockMesh(TexturedBatchKey.MeshAlphaTest, m_standalonePaintBlockMesh)
            );

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int color2 = GetColor(Terrain.ExtractData(value));
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBucketBlockMesh, color, 2f * size, ref matrix, environmentData);
            } else {
                BlockRenderer.DrawMeshBlock(primitivesRenderer, m_standaloneBucketBlockMesh, texture, color, 2f * size, ref matrix, environmentData);
            }
            if (texture == null) {
                BlockRenderer.DrawMeshBlock(
                    primitivesRenderer,
                    m_standalonePaintBlockMesh,
                    color * SubsystemPalette.GetColor(environmentData, color2),
                    2f * size,
                    ref matrix,
                    environmentData
                );
            } else {
                BlockRenderer.DrawMeshBlock(
                    primitivesRenderer,
                    m_standalonePaintBlockMesh,
                    texture,
                    color * SubsystemPalette.GetColor(environmentData, color2),
                    2f * size,
                    ref matrix,
                    environmentData
                );
            }
        }

        public override IEnumerable<long> GetCreativeValues() {
            int i = 0;
            while (i < 16) {
                yield return Terrain.MakeBlockValue(BuiltInBlocks.PaintBucket, 0, SetColor(0, i));
                int num = i + 1;
                i = num;
            }
        }

        public virtual IEnumerable<CraftingRecipe> GetProceduralCraftingRecipes() {
            string[] additives = [
                BlockRegistry.Current.Blocks[BuiltInBlocks.MalachiteChunk].Properties.Item.CraftingId,
                BlockRegistry.Current.Blocks[BuiltInBlocks.PurpleFlower].Properties.Item.CraftingId,
                BlockRegistry.Current.Blocks[BuiltInBlocks.SulphurChunk].Properties.Item.CraftingId,
                BlockRegistry.Current.Blocks[BuiltInBlocks.CoalChunk].Properties.Item.CraftingId
            ];
            int color = 0;
            while (color < 16) {
                int num2;
                for (int additive = 0; additive < 4; additive = num2) {
                    int num = CombineColors(color, 1 << additive);
                    if (num != color) {
                        CraftingRecipe craftingRecipe = new() {
                            Description = string.Format(LanguageControl.Get(fName, "1"), SubsystemPalette.GetName(null, num, null)),
                            ResultValue = Terrain.MakeBlockValue(BuiltInBlocks.PaintBucket, 0, num),
                            ResultCount = 1,
                            RequiredHeatLevel = 1f,
                            Ingredients = {
                                [0] = $"{BlockRegistry.Current.Blocks[BuiltInBlocks.PaintBucket].Properties.Item.CraftingId}:{color.ToString(CultureInfo.InvariantCulture)}",
                                [1] = additives[additive]
                            }
                        };
                        yield return craftingRecipe;
                    }
                    num2 = additive + 1;
                }
                num2 = color + 1;
                color = num2;
            }
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int color = GetColor(Terrain.ExtractData(value));
            return SubsystemPalette.GetName(subsystemTerrain, color, LanguageControl.GetBlock("PaintBucketBlock", "DisplayName"));
        }

        public override long GetDamageDestructionValue(long value) => Terrain.MakeBlockValue(BuiltInBlocks.EmptyBucket);

        public static int GetColor(int data) => data & 0xF;

        public static int SetColor(int data, int color) => (data & -16) | (color & 0xF);

        public static Vector4 ColorToCmyk(int color) {
            int num = color & 1;
            int num2 = (color >> 1) & 1;
            int num3 = (color >> 2) & 1;
            int num4 = (color >> 3) & 1;
            return new Vector4(num, num2, num3, num4);
        }

        public static int CmykToColor(Vector4 cmyk) {
            if (cmyk.W <= 1f) {
                int num = (int)MathF.Round(MathUtils.Saturate(cmyk.X));
                int num2 = (int)MathF.Round(MathUtils.Saturate(cmyk.Y));
                int num3 = (int)MathF.Round(MathUtils.Saturate(cmyk.Z));
                int num4 = (int)MathF.Round(MathUtils.Saturate(cmyk.W));
                return num | (num2 << 1) | (num3 << 2) | (num4 << 3);
            }
            return 15;
        }

        public static int CombineColors(int color1, int color2) => CmykToColor(ColorToCmyk(color1) + ColorToCmyk(color2));
    }
}