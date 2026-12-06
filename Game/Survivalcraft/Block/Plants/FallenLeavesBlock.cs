using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("fallen_leaves")]
    public class FallenLeavesBlock : CubeBlock {
        public const float m_height = 0.0625f;

        public BoundingBox[] m_collisionBoxes = [new(new Vector3(0f, 0f, 0f), new Vector3(1f, m_height, 1f))];

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            Color sideColor = new(180, 170, 160);
            Color color = GetColor(x, y, z);
            Color color2 = GetColor(x, y, z + 1);
            Color color3 = GetColor(x + 1, y, z);
            Color color4 = GetColor(x + 1, y, z + 1);
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                m_height,
                m_height,
                m_height,
                m_height,
                sideColor,
                color,
                color3,
                color4,
                color2,
                -1,
                texture == null ? geometry.AlphaTestSubsetsByFace : geometry.GetGeometry(texture).AlphaTestSubsetsByFace
            );
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
                    m_height,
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
                    new Vector3(size),
                    m_height,
                    ref matrix,
                    color,
                    color,
                    environmentData,
                    texture
                );
            }
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            long value,
            float strength) {
            Color color = GetColor(Terrain.ToCell(position.X), Terrain.ToCell(position.Y), Terrain.ToCell(position.Z));
            return new BlockDebrisParticleSystem(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, color, GetFaceTextureSlot(4, value));
        }

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            long oldValue,
            long newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            showDebris = Drops.AddStateDrops(subsystemTerrain.RuntimeServices.BlockRegistry, Random, dropValues, 0);
        }

        public override BoundingBox[] GetCustomCollisionBoxes(SubsystemTerrain terrain, long value) => m_collisionBoxes;

        public static Color GetColor(int x, int y, int z) {
            uint num = (uint)MathUtils.Hash(x + y * 59 + z * 2411);
            return Color.Lerp(new Color(128, 110, 110), new Color(255, 255, 220), num / 4.2949673E+09f);
        }
    }
}