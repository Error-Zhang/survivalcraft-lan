using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("grass")]
    public class GrassBlock : CubeBlock, IPlantSupport {
        public override int GetFaceTextureSlot(int face, long value) {
            switch (face) {
                case 4: return Textures.TopSlot >= 0 ? Textures.TopSlot : 0;
                case 5: return Textures.BottomSlot >= 0 ? Textures.BottomSlot : 2;
                default:
                    if (Terrain.ExtractData(value) == 0) {
                        return Textures.SideSlot >= 0 ? Textures.SideSlot : 3;
                    }
                    return Textures.GetNamedFaceSlot("Side", variant: "SnowCovered");
            }
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            Color topColor = color * BlockColorsMap.Grass.Lookup(environmentData.Temperature, environmentData.Humidity);
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
                    ref matrix,
                    color,
                    topColor,
                    environmentData
                );
            }
            else {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
                    ref matrix,
                    color,
                    topColor,
                    environmentData,
                    texture
                );
            }
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            Color topColor = BlockColorsMap.Grass.Lookup(generator.Terrain, x, y, z);
            Color topColor2 = BlockColorsMap.Grass.Lookup(generator.Terrain, x + 1, y, z);
            Color topColor3 = BlockColorsMap.Grass.Lookup(generator.Terrain, x + 1, y, z + 1);
            Color topColor4 = BlockColorsMap.Grass.Lookup(generator.Terrain, x, y, z + 1);
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                1f,
                1f,
                1f,
                1f,
                Color.White,
                topColor,
                topColor2,
                topColor3,
                topColor4,
                -1,
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) => new(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, Color.White, 2);

        public bool IsSuitableForPlants(long value, long plantValue) => true;
    }
}