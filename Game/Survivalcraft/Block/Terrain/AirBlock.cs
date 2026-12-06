using Engine;
using Engine.Graphics;

namespace Game {
    [BlockId("air")]
    public class AirBlock : Block {
        public const string fName = "AirBlock";

        public override void DrawBlock(PrimitivesRenderer3D primitivesRenderer,
            long value,
            Color color,
            float size,
            ref Matrix matrix,
            DrawBlockEnvironmentData environmentData) {
            if (Terrain.ExtractContents(value) != BuiltInBlocks.Air) {
                BlockRenderer.DrawFlatOrImageExtrusionBlock(
                    primitivesRenderer,
                    111,
                    size,
                    ref matrix,
                    GetDefaultTexture(value),
                    color,
                    false,
                    environmentData
                );
            }
        }

        public override void GenerateTerrainVertices(BlockGeometryGenerator generator, TerrainGeometry geometry, long value, int x, int y, int z) {
            if (Terrain.ExtractContents(value) != BuiltInBlocks.Air) {
                Texture2D texture = GetDefaultTexture(value);
                generator.GenerateCubeVertices(
                    BlockRegistry.Current.Blocks[BuiltInBlocks.DiamondChunk],
                    111,
                    x,
                    y,
                    z,
                    Color.Magenta,
                    texture == null ? geometry.OpaqueSubsetsByFace : geometry.GetGeometry(texture).OpaqueSubsetsByFace
                );
            }
        }

        public override IEnumerable<long> GetCreativeValues() {
            yield break;
        }

        public override string GetDisplayName(SubsystemTerrain subsystemTerrain, long value) {
            int content = Terrain.ExtractContents(value);
            if (content == BuiltInBlocks.Air) {
                return base.GetDisplayName(subsystemTerrain, value);
            }
            return $"{LanguageControl.Get(fName, "1")}({value})";
        }
    }
}