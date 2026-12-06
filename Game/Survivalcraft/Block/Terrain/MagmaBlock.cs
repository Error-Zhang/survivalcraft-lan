using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("magma")]
    public class MagmaBlock : FluidBlock {
        public new static int MaxLevel = 4;

        public MagmaBlock() : base(MaxLevel) { }

        public override bool IsFaceTransparent(SubsystemTerrain subsystemTerrain, int face, long value) {
            if (GetIsTop(Terrain.ExtractData(value))) {
                return face != 5;
            }
            return false;
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            GenerateFluidTerrainVertices(
                generator,
                value,
                x,
                y,
                z,
                Color.White,
                Color.White,
                texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
            );
        }

        public override bool ShouldAvoid(long value) => true;

        public override bool ShouldAvoid(long value, ComponentPilot componentPilot) {
            ComponentHealth componentHealth = componentPilot.m_componentCreature.ComponentHealth;
            if (componentHealth.MagmaResilience == float.PositiveInfinity) {
                return false;
            }
            return base.ShouldAvoid(value, componentPilot);
        }
    }
}
