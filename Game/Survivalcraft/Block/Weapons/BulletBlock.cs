using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("bullet")]
    public class BulletBlock : FlatBlock {
        public enum BulletType {
            MusketBall = 0,
            Buckshot = 1,
            BuckshotBall = 2
        }

        public static float[] m_sizes = [1f, 1f, 0.33f];

        public static float[] m_weaponPowers = [80f, 0f, 3.6f];

        public static float[] m_explosionPressures = new float[3];

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) { }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int bulletType = (int)GetBulletType(Terrain.ExtractData(value));
            float size2 = bulletType >= 0 && bulletType < m_sizes.Length ? size * m_sizes[bulletType] : size;
            BlockRenderer.DrawFlatOrImageExtrusionBlock(
                primitivesRenderer,
                value,
                size2,
                ref matrix,
                GetDefaultTexture(value),
                color,
                false,
                environmentData
            );
        }

        public override float GetProjectilePower(long value) {
            int bulletType = (int)GetBulletType(Terrain.ExtractData(value));
            if (bulletType < 0
                || bulletType >= m_weaponPowers.Length) {
                return 0f;
            }
            return m_weaponPowers[bulletType];
        }

        public override float GetExplosionPressure(long value) {
            int bulletType = (int)GetBulletType(Terrain.ExtractData(value));
            if (bulletType < 0
                || bulletType >= m_explosionPressures.Length) {
                return 0f;
            }
            return m_explosionPressures[bulletType];
        }

        public override IEnumerable<long> GetCreativeValues() {
            foreach (BulletType bulletType in Enum.GetValues<BulletType>()) {
                yield return Terrain.MakeBlockValue(BlockIndex, 0, SetBulletType(0, bulletType));
            }
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int bulletType = (int)GetBulletType(Terrain.ExtractData(value));
            if (bulletType < 0
                || bulletType >= Enum.GetValues<BulletType>().Length) {
                return string.Empty;
            }
            return LanguageControl.Get("BulletBlock", bulletType);
        }

        public override int GetFaceTextureSlot(int face, long value) {
            string variant = GetBulletType(Terrain.ExtractData(value)) switch {
                BulletType.Buckshot => nameof(BulletType.Buckshot),
                BulletType.BuckshotBall => nameof(BulletType.BuckshotBall),
                _ => nameof(BulletType.MusketBall)
            };
            return Textures.GetVariantSlot(variant);
        }

        public static BulletType GetBulletType(int data) => (BulletType)(data & 0xF);

        public static int SetBulletType(int data, BulletType bulletType) => (data & -16) | ((int)bulletType & 15);
    }
}