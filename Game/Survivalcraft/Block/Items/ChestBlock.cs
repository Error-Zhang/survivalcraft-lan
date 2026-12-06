using Engine;

namespace Game {
    [BlockId("chest")]
    public class ChestBlock : CubeBlock {
        public override int GetFaceTextureSlot(int face, long value) {
            if (face is 4 or 5) {
                return base.GetFaceTextureSlot(face, value);
            }
            int front = Math.Min(Terrain.ExtractData(value), 3);
            return face == front
                ? Textures.GetNamedFaceSlot("Front")
                : face == CellFace.OppositeFace(front)
                    ? Textures.GetNamedFaceSlot("Back")
                    : Textures.GetNamedFaceSlot("Side");
        }

        public override BlockPlacementData GetPlacementValue(SubsystemTerrain subsystemTerrain,
            ComponentMiner componentMiner,
            long value,
            TerrainRaycastResult raycastResult) {
            Vector3 forward = Matrix.CreateFromQuaternion(componentMiner.ComponentCreature.ComponentCreatureModel.EyeRotation).Forward;
            float num = Vector3.Dot(forward, Vector3.UnitZ);
            float num2 = Vector3.Dot(forward, Vector3.UnitX);
            float num3 = Vector3.Dot(forward, -Vector3.UnitZ);
            float num4 = Vector3.Dot(forward, -Vector3.UnitX);
            int data = num == MathUtils.Max(num, num2, num3, num4) ? 2 :
                num2 == MathUtils.Max(num2, num3, num4) ? 3 :
                num3 == Math.Max(num3, num4) ? 0 : 1;
            BlockPlacementData result = default;
            result.Value = Terrain.ReplaceData(Terrain.ReplaceContents(BuiltInBlocks.Chest), data);
            result.CellFace = raycastResult.CellFace;
            return result;
        }
    }
}