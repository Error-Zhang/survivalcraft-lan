using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("seagrass")]
    public class SeagrassBlock : WaterPlantBlock {
        public override int GetFaceTextureSlot(int face, long value) {
            if (face < 0) {
                return Textures.GetNamedFaceSlot("Inventory");
            }
            return base.GetFaceTextureSlot(face, value);
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            BlockRenderer.DrawFlatOrImageExtrusionBlock(
                primitivesRenderer,
                value,
                size,
                ref matrix,
                GetDefaultTexture(value),
                color * BlockColorsMap.Seagrass.Lookup(environmentData.Temperature, environmentData.Humidity),
                false,
                environmentData
            );
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            Color color = BlockColorsMap.Seagrass.Lookup(generator.Terrain, x, y, z);
            generator.GenerateCrossfaceVertices(
                this,
                value,
                x,
                y,
                z,
                color,
                GetFaceTextureSlot(-1, value),
                texture == null ? geometry.SubsetAlphaTest : geometry.GetGeometry(texture).SubsetAlphaTest
            );
            base.GenerateTerrainVertices(generator, geometry, value, x, y, z);
        }

        public override BlockDebrisParticleSystem
            CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain, Vector3 position, long value, float strength) => new(
            subsystemTerrain,
            position,
            0.75f * strength,
            Properties.Appearance.DestructionDebrisScale,
            BlockColorsMap.Seagrass.Lookup(
                subsystemTerrain.Terrain,
                Terrain.ToCell(position.X),
                Terrain.ToCell(position.Y),
                Terrain.ToCell(position.Z)
            ),
            104
        );
    }
}