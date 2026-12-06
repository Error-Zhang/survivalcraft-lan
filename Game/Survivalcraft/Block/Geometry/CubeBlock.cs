using Engine;
using Engine.Graphics;

namespace Game {
    public class CubeBlock : Block {
        internal CubePaint Painting { get; init; }

        public override int GetFaceTextureSlot(int face, long value) =>
            Painting?.GetPaintColor(value) != null
                ? Textures.GetVariantSlot("Painted", Painting.FallbackTextureSlot)
                : base.GetFaceTextureSlot(face, value);

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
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
            long value,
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

        public override IEnumerable<long> GetCreativeValues() =>
            Painting?.GetCreativeValues(BlockIndex) ?? base.GetCreativeValues();

        internal override double GetExpectedDropExperience(long value) =>
            Painting?.GetPaintColor(value) != null ? 0d : base.GetExpectedDropExperience(value);

        public override void GetDropValues(SubsystemTerrain terrain, long oldValue, long newValue, int toolLevel,
            List<BlockDropValue> dropValues, out bool showDebris) {
            if (Painting?.GetPaintColor(oldValue) is int color) {
                showDebris = !(toolLevel >= Properties.Mining.RequiredToolLevel) || Painting.AddDrops(terrain.RuntimeServices.BlockRegistry, Drops, Random, oldValue, color, dropValues);
                return;
            }
            base.GetDropValues(terrain, oldValue, newValue, toolLevel, dropValues, out showDebris);
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain terrain, Vector3 position, long value, float strength) {
            if (Painting == null) {
                return base.CreateDebrisParticleSystem(terrain, position, value, strength);
            }
            Color color = SubsystemPalette.GetColor(terrain, Painting.GetPaintColor(value));
            return new(terrain, position, strength, Properties.Appearance.DestructionDebrisScale, color, GetFaceTextureSlot(0, value));
        }

        public override string GetDisplayName(SubsystemTerrain terrain, long value) {
            string name = base.GetDisplayName(terrain, value);
            return Painting == null ? name : SubsystemPalette.GetName(terrain, Painting.GetPaintColor(value), name);
        }

        public override string GetCategory(long value) =>
            Painting?.GetPaintColor(value) != null ? "Painted" : base.GetCategory(value);
    }
}
