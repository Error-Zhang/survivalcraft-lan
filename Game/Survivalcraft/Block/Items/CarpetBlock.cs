using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("carpet")]
    public class CarpetBlock : CubeBlock, IAdHocCraftingRecipeProvider, IFurnitureAppearance {
        public BoundingBox[] m_collisionBoxes = [new(new Vector3(0f, 0f, 0f), new Vector3(1f, 0.0625f, 1f))];

        public override bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, long value) => face != 5;

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            int data = Terrain.ExtractData(value);
            Color fabricColor = SubsystemPalette.GetFabricColor(generator, GetColor(data));
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                0.0625f,
                0.0625f,
                0.0625f,
                0.0625f,
                fabricColor,
                fabricColor,
                fabricColor,
                fabricColor,
                fabricColor,
                -1,
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int data = Terrain.ExtractData(value);
            color *= SubsystemPalette.GetFabricColor(environmentData, GetColor(data));
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size, 0.0625f * size, size),
                    ref matrix,
                    color,
                    color,
                    environmentData
                );
            }
            else {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size, 0.0625f * size, size),
                    ref matrix,
                    color,
                    color,
                    environmentData,
                    texture
                );
            }
        }

        public override IEnumerable<long> GetCreativeValues() {
            int i = 0;
            while (i < 16) {
                yield return Terrain.MakeBlockValue(BuiltInBlocks.Carpet, 0, i);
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
            showDebris = true;
            if (toolLevel >= Properties.Mining.RequiredToolLevel) {
                int data = Terrain.ExtractData(oldValue);
                showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, data, BlockIndex);
            }
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) {
            int data = Terrain.ExtractData(value);
            Color fabricColor = SubsystemPalette.GetFabricColor(subsystemTerrain, GetColor(data));
            return new BlockDebrisParticleSystem(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, fabricColor, Textures.DefaultSlot);
        }

        public virtual CraftingRecipe GetAdHocCraftingRecipe(SubsystemTerrain subsystemTerrain,
            string[] ingredients,
            float heatLevel,
            float playerLevel) {
            if (heatLevel < 1f) {
                return null;
            }
            List<string> list = ingredients.Where(i => !string.IsNullOrEmpty(i)).ToList();
            if (list.Count == 2) {
                long num = 0;
                long num2 = 0;
                long num3 = 0;
                foreach (string item in list) {
                    CraftingRecipesManager.DecodeIngredient(item, out string craftingId, out int? data);
                    if (craftingId == BlockRegistry.Current.Blocks[BuiltInBlocks.Carpet].Properties.Item.CraftingId) {
                        num3 = Terrain.MakeBlockValue(BuiltInBlocks.Carpet, 0, data ?? 0);
                    }
                    else if (craftingId == BlockRegistry.Current.Blocks[BuiltInBlocks.PaintBucket].Properties.Item.CraftingId) {
                        num = Terrain.MakeBlockValue(BuiltInBlocks.PaintBucket, 0, data ?? 0);
                    }
                    else if (craftingId == BlockRegistry.Current.Blocks[BuiltInBlocks.PaintStripperBucket].Properties.Item.CraftingId) {
                        num2 = Terrain.MakeBlockValue(BuiltInBlocks.PaintStripperBucket, 0, data ?? 0);
                    }
                }
                if (num != 0
                    && num3 != 0) {
                    int num4 = Terrain.ExtractData(num3);
                    int color = PaintBucketBlock.GetColor(Terrain.ExtractData(num));
                    int damage = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintBucket].GetDamage(num);
                    Block block = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintBucket];
                    int num5 = PaintBucketBlock.CombineColors(num4, color);
                    if (num5 != num4) {
                        return new CraftingRecipe {
                            ResultCount = 1,
                            ResultValue = Terrain.MakeBlockValue(BuiltInBlocks.Carpet, 0, num5),
                            RemainsCount = 1,
                            RemainsValue =
                                BlockDurability.DamageItem(Terrain.MakeBlockValue(BuiltInBlocks.PaintBucket, 0, color), damage + MathUtils.Max(block.Properties.Tool.Durability / 4, 1)),
                            RequiredHeatLevel = 1f,
                            Description = $"Dye carpet {SubsystemPalette.GetName(subsystemTerrain, color, null)}",
                            Ingredients = (string[])ingredients.Clone()
                        };
                    }
                }
                if (num2 != 0
                    && num3 != 0) {
                    int num6 = Terrain.ExtractData(num3);
                    int damage2 = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintStripperBucket].GetDamage(num2);
                    Block block2 = BlockRegistry.Current.Blocks[BuiltInBlocks.PaintStripperBucket];
                    if (num6 != 0) {
                        return new CraftingRecipe {
                            ResultCount = 1,
                            ResultValue = Terrain.MakeBlockValue(BuiltInBlocks.Carpet, 0, 0),
                            RemainsCount = 1,
                            RemainsValue = BlockDurability.DamageItem(
                                Terrain.MakeBlockValue(BuiltInBlocks.PaintStripperBucket, 0, 0),
                                damage2 + MathUtils.Max(block2.Properties.Tool.Durability / 4, 1)
                            ),
                            RequiredHeatLevel = 1f,
                            Description = "Undye carpet",
                            Ingredients = (string[])ingredients.Clone()
                        };
                    }
                }
            }
            return null;
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => m_collisionBoxes;

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int value2 = Terrain.ExtractData(value);
            return SubsystemPalette.GetName(subsystemTerrain, value2, LanguageControl.GetBlock("CarpetBlock", "DisplayName"));
        }

        public static int GetColor(int data) => data & 0xF;

        public static int SetColor(int data, int color) => (data & -16) | (color & 0xF);

        public Color? GetFurnitureColor(long value, SubsystemPalette subsystemPalette) => subsystemPalette?.GetFabricColor(GetColor(Terrain.ExtractData(value))) ?? Color.White;
    }
}
