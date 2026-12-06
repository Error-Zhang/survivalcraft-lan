using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("water")]
    public class WaterBlock : FluidBlock, IFurnitureAppearance {
        public new static int MaxLevel = 7;

        public WaterBlock() : base(MaxLevel) { }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            Texture2D texture = GetDefaultTexture(value);
            Color sideColor;
            Color color = sideColor = BlockColorsMap.Water.Lookup(generator.Terrain, x, y, z);
            sideColor.A = byte.MaxValue;
            Color topColor = color;
            topColor.A = 0;
            GenerateFluidTerrainVertices(
                generator,
                value,
                x,
                y,
                z,
                sideColor,
                topColor,
                texture == null ? geometry.TransparentSubsetsByFace : geometry.GetGeometry(texture).TransparentSubsetsByFace
            );
        }

        public Color? GetFurnitureColor(long value, SubsystemPalette subsystemPalette) => BlockColorsMap.Water.Lookup(12, 12);
    }
}
