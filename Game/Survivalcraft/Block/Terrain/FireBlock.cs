using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("fire")]
    public class FireBlock : Block {
        int[] m_animationTextures;

        public override void Initialize() {
            base.Initialize();
            m_animationTextures = BlockTextureAtlas.GetAnimationFrames(Textures.DefaultSlot, 3);
        }

        int GetAnimationTexture(int height) => m_animationTextures?[height] ?? Textures.DefaultSlot + 16 * height;

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            TerrainGeometrySubset[] alphaTestSubsetsByFace = texture == null ? geometry.AlphaTestSubsetsByFace : geometry.GetGeometry(texture).AlphaTestSubsetsByFace;
            int textureSlotCount = alphaTestSubsetsByFace[0].UsesBlockAtlas ? 0 : GetTextureSlotCount(value);
            int data = Terrain.ExtractData(value);
            long value2 = y + 1 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 1, z) : 0;
            int num = Terrain.ExtractContents(value2);
            int data2 = Terrain.ExtractData(value2);
            long value3 = y + 2 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 2, z) : 0;
            int num2 = Terrain.ExtractContents(value3);
            int data3 = Terrain.ExtractData(value3);
            if (HasFireOnFace(data, 0)) {
                long value4 = y + 1 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 1, z + 1) : 0;
                int num3 = Terrain.ExtractContents(value4);
                int data4 = Terrain.ExtractData(value4);
                long value5 = y + 2 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 2, z + 1) : 0;
                int num4 = Terrain.ExtractContents(value5);
                int data5 = Terrain.ExtractData(value5);
                int num5 = GetAnimationTexture(0);
                if ((num == BuiltInBlocks.Fire && HasFireOnFace(data2, 0))
                    || (num3 == BuiltInBlocks.Fire && HasFireOnFace(data4, 2))) {
                    num5 = GetAnimationTexture(1);
                    if ((num2 == BuiltInBlocks.Fire && HasFireOnFace(data3, 0))
                        || (num4 == BuiltInBlocks.Fire && HasFireOnFace(data5, 2))) {
                        num5 = GetAnimationTexture(2);
                    }
                }
                DynamicArray<TerrainVertex> vertices = alphaTestSubsetsByFace[0].Vertices;
                PooledDynamicArray<int> indices = alphaTestSubsetsByFace[0].Indices;
                int count = vertices.Count;
                vertices.Count += 4;
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x,
                    y,
                    z + 1,
                    Color.White,
                    num5,
                    textureSlotCount,
                    0,
                    ref vertices.Array[count]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y,
                    z + 1,
                    Color.White,
                    num5,
                    textureSlotCount,
                    1,
                    ref vertices.Array[count + 1]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y + 1,
                    z + 1,
                    Color.White,
                    num5,
                    textureSlotCount,
                    2,
                    ref vertices.Array[count + 2]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x,
                    y + 1,
                    z + 1,
                    Color.White,
                    num5,
                    textureSlotCount,
                    3,
                    ref vertices.Array[count + 3]
                );
                indices.Add(count);
                indices.Add(count + 1);
                indices.Add(count + 2);
                indices.Add(count + 2);
                indices.Add(count + 1);
                indices.Add(count);
                indices.Add(count + 2);
                indices.Add(count + 3);
                indices.Add(count);
                indices.Add(count);
                indices.Add(count + 3);
                indices.Add(count + 2);
            }
            if (HasFireOnFace(data, 1)) {
                long value6 = y + 1 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x + 1, y + 1, z) : 0;
                int num6 = Terrain.ExtractContents(value6);
                int data6 = Terrain.ExtractData(value6);
                long value7 = y + 2 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x + 1, y + 2, z) : 0;
                int num7 = Terrain.ExtractContents(value7);
                int data7 = Terrain.ExtractData(value7);
                int num8 = GetAnimationTexture(0);
                if ((num == BuiltInBlocks.Fire && HasFireOnFace(data2, 1))
                    || (num6 == BuiltInBlocks.Fire && HasFireOnFace(data6, 3))) {
                    num8 = GetAnimationTexture(1);
                    if ((num2 == BuiltInBlocks.Fire && HasFireOnFace(data3, 1))
                        || (num7 == BuiltInBlocks.Fire && HasFireOnFace(data7, 3))) {
                        num8 = GetAnimationTexture(2);
                    }
                }
                DynamicArray<TerrainVertex> vertices2 = alphaTestSubsetsByFace[1].Vertices;
                PooledDynamicArray<int> indices2 = alphaTestSubsetsByFace[1].Indices;
                int count2 = vertices2.Count;
                vertices2.Count += 4;
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y,
                    z,
                    Color.White,
                    num8,
                    textureSlotCount,
                    0,
                    ref vertices2.Array[count2]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y + 1,
                    z,
                    Color.White,
                    num8,
                    textureSlotCount,
                    3,
                    ref vertices2.Array[count2 + 1]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y + 1,
                    z + 1,
                    Color.White,
                    num8,
                    textureSlotCount,
                    2,
                    ref vertices2.Array[count2 + 2]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y,
                    z + 1,
                    Color.White,
                    num8,
                    textureSlotCount,
                    1,
                    ref vertices2.Array[count2 + 3]
                );
                indices2.Add(count2);
                indices2.Add(count2 + 1);
                indices2.Add(count2 + 2);
                indices2.Add(count2 + 2);
                indices2.Add(count2 + 1);
                indices2.Add(count2);
                indices2.Add(count2 + 2);
                indices2.Add(count2 + 3);
                indices2.Add(count2);
                indices2.Add(count2);
                indices2.Add(count2 + 3);
                indices2.Add(count2 + 2);
            }
            if (HasFireOnFace(data, 2)) {
                long value8 = y + 1 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 1, z - 1) : 0;
                int num9 = Terrain.ExtractContents(value8);
                int data8 = Terrain.ExtractData(value8);
                long value9 = y + 2 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x, y + 2, z - 1) : 0;
                int num10 = Terrain.ExtractContents(value9);
                int data9 = Terrain.ExtractData(value9);
                int num11 = GetAnimationTexture(0);
                if ((num == BuiltInBlocks.Fire && HasFireOnFace(data2, 2))
                    || (num9 == BuiltInBlocks.Fire && HasFireOnFace(data8, 0))) {
                    num11 = GetAnimationTexture(1);
                    if ((num2 == BuiltInBlocks.Fire && HasFireOnFace(data3, 2))
                        || (num10 == BuiltInBlocks.Fire && HasFireOnFace(data9, 0))) {
                        num11 = GetAnimationTexture(2);
                    }
                }
                DynamicArray<TerrainVertex> vertices3 = alphaTestSubsetsByFace[2].Vertices;
                PooledDynamicArray<int> indices3 = alphaTestSubsetsByFace[2].Indices;
                int count3 = vertices3.Count;
                vertices3.Count += 4;
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x,
                    y,
                    z,
                    Color.White,
                    num11,
                    textureSlotCount,
                    0,
                    ref vertices3.Array[count3]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y,
                    z,
                    Color.White,
                    num11,
                    textureSlotCount,
                    1,
                    ref vertices3.Array[count3 + 1]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x + 1,
                    y + 1,
                    z,
                    Color.White,
                    num11,
                    textureSlotCount,
                    2,
                    ref vertices3.Array[count3 + 2]
                );
                BlockGeometryGenerator.SetupLitCornerVertex(
                    x,
                    y + 1,
                    z,
                    Color.White,
                    num11,
                    textureSlotCount,
                    3,
                    ref vertices3.Array[count3 + 3]
                );
                indices3.Add(count3);
                indices3.Add(count3 + 2);
                indices3.Add(count3 + 1);
                indices3.Add(count3 + 1);
                indices3.Add(count3 + 2);
                indices3.Add(count3);
                indices3.Add(count3 + 2);
                indices3.Add(count3);
                indices3.Add(count3 + 3);
                indices3.Add(count3 + 3);
                indices3.Add(count3);
                indices3.Add(count3 + 2);
            }
            if (!HasFireOnFace(data, 3)) {
                return;
            }
            long value10 = y + 1 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x - 1, y + 1, z) : 0;
            int num12 = Terrain.ExtractContents(value10);
            int data10 = Terrain.ExtractData(value10);
            long value11 = y + 2 < TerrainColumn.Height ? generator.Terrain.GetCellValueFast(x - 1, y + 2, z) : 0;
            int num13 = Terrain.ExtractContents(value11);
            int data11 = Terrain.ExtractData(value11);
            int num14 = GetAnimationTexture(0);
            if ((num == BuiltInBlocks.Fire && HasFireOnFace(data2, 3))
                || (num12 == BuiltInBlocks.Fire && HasFireOnFace(data10, 1))) {
                num14 = GetAnimationTexture(1);
                if ((num2 == BuiltInBlocks.Fire && HasFireOnFace(data3, 3))
                    || (num13 == BuiltInBlocks.Fire && HasFireOnFace(data11, 1))) {
                    num14 = GetAnimationTexture(2);
                }
            }
            DynamicArray<TerrainVertex> vertices4 = alphaTestSubsetsByFace[3].Vertices;
            PooledDynamicArray<int> indices4 = alphaTestSubsetsByFace[3].Indices;
            int count4 = vertices4.Count;
            vertices4.Count += 4;
            BlockGeometryGenerator.SetupLitCornerVertex(
                x,
                y,
                z,
                Color.White,
                num14,
                textureSlotCount,
                0,
                ref vertices4.Array[count4]
            );
            BlockGeometryGenerator.SetupLitCornerVertex(
                x,
                y + 1,
                z,
                Color.White,
                num14,
                textureSlotCount,
                3,
                ref vertices4.Array[count4 + 1]
            );
            BlockGeometryGenerator.SetupLitCornerVertex(
                x,
                y + 1,
                z + 1,
                Color.White,
                num14,
                textureSlotCount,
                2,
                ref vertices4.Array[count4 + 2]
            );
            BlockGeometryGenerator.SetupLitCornerVertex(
                x,
                y,
                z + 1,
                Color.White,
                num14,
                textureSlotCount,
                1,
                ref vertices4.Array[count4 + 3]
            );
            indices4.Add(count4);
            indices4.Add(count4 + 2);
            indices4.Add(count4 + 1);
            indices4.Add(count4 + 1);
            indices4.Add(count4 + 2);
            indices4.Add(count4);
            indices4.Add(count4 + 2);
            indices4.Add(count4);
            indices4.Add(count4 + 3);
            indices4.Add(count4 + 3);
            indices4.Add(count4);
            indices4.Add(count4 + 2);
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) { }

        public override bool ShouldAvoid(long value) => true;

        public static bool HasFireOnFace(int data, int face) {
            if (data == 0) {
                return true;
            }
            if ((data & (1 << face)) != 0) {
                return true;
            }
            return false;
        }
    }
}
