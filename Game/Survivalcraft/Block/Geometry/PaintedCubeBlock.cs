using Engine;
using Engine.Graphics;

namespace Game {
    public class PaintedCubeBlock : CubeBlock, IPaintableBlock {
        public int m_coloredTextureSlot;
        readonly int m_paintStateVersion;

        int ColoredTextureSlot => Textures.GetVariantSlot("Painted", m_coloredTextureSlot);

        protected internal PaintedCubeBlock() : this(-1) { }

        public PaintedCubeBlock(int coloredTextureSlot) : this(coloredTextureSlot, 1) { }

        internal PaintedCubeBlock(int coloredTextureSlot, int paintStateVersion) {
            if (paintStateVersion is not (1 or 2)) {
                throw new InvalidDataException($"Unsupported PaintStateVersion {paintStateVersion}. Expected 1 or 2.");
            }
            m_coloredTextureSlot = coloredTextureSlot;
            m_paintStateVersion = paintStateVersion;
        }

        protected override BlockDamageLayout DamageLayout => m_paintStateVersion == 2 ? new(5, 0x7FF) : base.DamageLayout;

        public override int GetFaceTextureSlot(int face, int value) {
            if (!IsColored(Terrain.ExtractData(value))) {
                return base.GetFaceTextureSlot(face, value);
            }
            return ColoredTextureSlot;
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, int value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            int data = Terrain.ExtractData(value);
            Color color = SubsystemPalette.GetColor(generator, GetColor(data));
            generator.GenerateCubeVertices(
                this,
                value,
                x,
                y,
                z,
                color,
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            int value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            int data = Terrain.ExtractData(value);
            color *= SubsystemPalette.GetColor(environmentData, GetColor(data));
            Texture2D texture = GetDefaultTexture(value);
            if (texture == null) {
                BlocksManager.DrawCubeBlock(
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
                BlocksManager.DrawCubeBlock(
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

        public override IEnumerable<int> GetCreativeValues() {
            yield return Terrain.MakeBlockValue(BlockIndex);
            int i = 0;
            while (i < 16) {
                yield return Terrain.MakeBlockValue(BlockIndex, 0, PaintStateCodec.WriteColor(0, i, m_paintStateVersion));
                int num = i + 1;
                i = num;
            }
        }

        internal override double GetExpectedDropExperience(int value) =>
            GetPaintColor(value).HasValue ? 0d : base.GetExpectedDropExperience(value);

        public override void GetDropValues(SubsystemTerrain subsystemTerrain,
            int oldValue,
            int newValue,
            int toolLevel,
            List<BlockDropValue> dropValues,
            out bool showDebris) {
            int data = Terrain.ExtractData(oldValue);
            if (GetColor(data).HasValue) {
                showDebris = true;
                if (toolLevel >= Properties.Mining.RequiredToolLevel) {
                    showDebris = Drops.AddStateDrops(Random, dropValues, PaintStateCodec.WriteColor(data, GetColor(data), m_paintStateVersion), includeExperience: false);
                }
            }
            else {
                base.GetDropValues(subsystemTerrain, oldValue, newValue, toolLevel, dropValues, out showDebris);
            }
        }

        public override BlockDebrisParticleSystem CreateDebrisParticleSystem(SubsystemTerrain subsystemTerrain,
            Vector3 position,
            int value,
            float strength) {
            int data = Terrain.ExtractData(value);
            Color color = SubsystemPalette.GetColor(subsystemTerrain, GetColor(data));
            return new BlockDebrisParticleSystem(subsystemTerrain, position, strength, Properties.Appearance.DestructionDebrisScale, color, GetFaceTextureSlot(0, value));
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, int value) {
            int data = Terrain.ExtractData(value);
            return SubsystemPalette.GetName(
                subsystemTerrain,
                GetColor(data),
                base.GetDisplayName(subsystemTerrain, value)
            );
        }

        public override string GetCategory(int value) {
            if (!GetColor(Terrain.ExtractData(value)).HasValue) {
                return base.GetCategory(value);
            }
            return "Painted";
        }

        public int? GetPaintColor(int value) => GetColor(Terrain.ExtractData(value));

        public int Paint(SubsystemTerrain terrain, int value, int? color) {
            int data = Terrain.ExtractData(value);
            return Terrain.ReplaceData(value, PaintStateCodec.WriteColor(data, color, m_paintStateVersion));
        }

        public static bool IsColored(int data) => GetColor(data).HasValue;

        public static int? GetColor(int data) => PaintStateCodec.ReadColor(data);

        public static int SetColor(int data, int? color) => PaintStateCodec.WriteColor(data, color, 1);
    }
}
