using Engine;
using Engine.Graphics;

namespace Game {
    public class CubeBlock : Block {
        internal CubePaint Painting { get; init; }

        protected override BlockDamageLayout DamageLayout => Painting?.DamageLayout ?? base.DamageLayout;

        public override int GetFaceTextureSlot(int face, int value) =>
            Painting?.GetPaintColor(value) != null
                ? Textures.GetVariantSlot("Painted", Painting.FallbackTextureSlot)
                : base.GetFaceTextureSlot(face, value);

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, int value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                SubsystemPalette.GetColor(generator, Painting?.GetPaintColor(value)),
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            if (Painting != null) {
                color *= SubsystemPalette.GetColor(environmentData, Painting.GetPaintColor(value));
            }
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlockRenderer.DrawCubeBlock(
                    primitivesRenderer,
                    value,
                    new Vector3(size),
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
                    ref matrix,
                    color,
                    color,
                    environmentData,
                    texture
                );
            }
        }

        public override IEnumerable<int> GetCreativeValues() =>
            Painting?.GetCreativeValues(BlockIndex) ?? base.GetCreativeValues();

        internal override double GetExpectedDropExperience(int value) =>
            Painting?.GetPaintColor(value) != null ? 0d : base.GetExpectedDropExperience(value);

        public override void GetDropValues(SubsystemTerrain terrain, int oldValue, int newValue, int toolLevel,
            List<BlockDropValue> dropValues, out bool showDebris) {
            if (Painting?.GetPaintColor(oldValue) is int color) {
                showDebris = !(toolLevel >= Properties.Mining.RequiredToolLevel) || Painting.AddDrops(Drops, Random, oldValue, color, dropValues);
                return;
            }
            base.GetDropValues(terrain, oldValue, newValue, toolLevel, dropValues, out showDebris);
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain terrain, Vector3 position, int value, float strength) {
            if (Painting == null) {
                return base.CreateDebrisParticleSystem(terrain, position, value, strength);
            }
            Color color = SubsystemPalette.GetColor(terrain, Painting.GetPaintColor(value));
            return new(terrain, position, strength, Properties.Appearance.DestructionDebrisScale, color, GetFaceTextureSlot(0, value));
        }

        public override string GetDisplayName(SubsystemTerrain terrain, int value) {
            string name = base.GetDisplayName(terrain, value);
            return Painting == null ? name : SubsystemPalette.GetName(terrain, Painting.GetPaintColor(value), name);
        }

        public override string GetCategory(int value) =>
            Painting?.GetPaintColor(value) != null ? "Painted" : base.GetCategory(value);
    }
}
